# Enrollment REST and Error Catalog

## Scope and source of truth

This is the target HTTP design for the **Enrollment bounded context**. Lab 5's
Payment-specific state diagram and contract are not present in this checkout;
the existing Lab 4 artifact is `docs/contracts/openapi-enrollment.yaml`, so this
catalog updates Enrollment rather than inventing a Payment service contract.
Only one bounded context is covered. The context map's existing Course Catalog,
Course Management, Student Account, and external Payment Gateway/ACL
relationships remain unchanged. Enrollment does not call Progress and
Certification directly, and no new cross-context relationship is introduced.

The Enrollment domain currently exposes an active/cancelled lifecycle:
construction creates an active Enrollment, `Cancel()` changes it to inactive,
and course access is granted only while active. Other states visible in the
shared Lab 2 canvas (such as payment, learning, refund, and completion states)
are not implemented in the Enrollment domain and are not added to this API
design. The aggregate's current names are `Enrollment`, `StudentId`, `CourseId`,
`IsActive`, `Cancel()`, and `CanAccessCourse()`.

The API is versioned under `/api/v1`. The existing controller currently uses
`/api/enrollments`, exposes `POST .../{id}/cancel`, and has no item or collection
GET endpoints. Its enrollment request currently carries only `studentId` and
`courseId`, and cancellation does not accept a reason body; the existing
OpenAPI request/response shapes also are not all implemented by the controller.
Therefore this document and the OpenAPI file define a target contract; they do
not claim that the current controllers implement it.

## REST endpoint catalog

Every write endpoint expresses a business intention through a noun-based
resource. There is deliberately no `PUT /enrollments/{id}` that replaces the
whole aggregate.

| Microservice | Method and path | CQRS command / query | Aggregate state: initial → target | Success | Safe? | Idempotency |
|---|---|---|---|---|---|---|
| Enrollment | `POST /api/v1/enrollments` | `EnrollStudent` | No aggregate → Active | `201 Created` with `Location: /api/v1/enrollments/{enrollmentId}` | No | POST is not inherently idempotent; same `Idempotency-Key` replays the original response |
| Enrollment | `GET /api/v1/enrollments` | `ListEnrollments` | Active/Cancelled → unchanged | `200 OK` | Yes | By definition |
| Enrollment | `GET /api/v1/enrollments/{enrollmentId}` | `GetEnrollment` | Active/Cancelled → unchanged | `200 OK` | Yes | By definition |
| Enrollment | `GET /api/v1/students/{studentId}/enrollments` | `ListStudentEnrollments` | Active/Cancelled → unchanged | `200 OK` | Yes | By definition |
| Enrollment | `POST /api/v1/enrollments/{enrollmentId}/cancellations` | `CancelEnrollment` | Active → Cancelled (`IsActive = false`) | `204 No Content` | No | Same key replays the original response; a new key against Cancelled conflicts |
| Enrollment | `GET /api/v1/enrollments/access?studentId={uuid}&courseId={uuid}` | `CheckCourseAccess` | Active/Cancelled → unchanged | `200 OK` | Yes | By definition |

### Collection pagination and API style

`GET /api/v1/enrollments` and
`GET /api/v1/students/{studentId}/enrollments` use cursor/keyset pagination.
The cursor represents the last `enrollmentId` returned; results are ordered
ascending by that stable identifier. Supported filters are `studentId`,
`courseId`, and `status` (`Active` or `Cancelled`). The only supported sort is
`enrollmentId` ascending. `pageSize` defaults to 20 and is capped at
`maxPageSize = 100`; an invalid or larger value is rejected rather than silently
increasing the cap.

Example response:

```json
{
  "items": [
    {
      "enrollmentId": "4c21fe35-2ca1-4548-b4ae-ec81a56e56b6",
      "studentId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
      "courseId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
      "status": "Active",
      "canAccessCourse": true
    }
  ],
  "pageSize": 20,
  "hasNextPage": true,
  "nextCursor": "4c21fe35-2ca1-4548-b4ae-ec81a56e56b6"
}
```

REST is suitable for these resource-oriented operations and the published
Enrollment contract. Consider gRPC for high-volume, low-latency
service-to-service calls with a stable typed schema or streaming needs.
Consider GraphQL for a client-facing screen that needs to compose and select
fields from several independently owned contexts; it should not make Enrollment
own another context's data or bypass its APIs.

## Idempotency for enrollment creation

`POST /api/v1/enrollments` is the critical operation. The client sends an
`Idempotency-Key` UUID created once for the business intent. The service hashes
the canonical request representation with SHA-256 and scopes the unique key to
the operation/route. Matching completed retries return the exact saved status,
body, and replayable headers, plus `Idempotent-Replayed: true`.

```mermaid
sequenceDiagram
    autonumber
    actor Client
    participant API as Enrollment API
    participant DB as Enrollment database
    participant Domain as EnrollStudent

    Client->>API: POST /api/v1/enrollments + Idempotency-Key
    API->>API: Canonicalize request; calculate SHA-256 request hash
    API->>DB: Look up (operation, key)
    alt New key
        API->>DB: Insert InProgress claim (unique key); commit claim
        Note over DB: Committed claim is visible to concurrent requests
        API->>Domain: Execute EnrollStudent
        Domain-->>API: New active Enrollment
        API->>DB: Begin transaction
        API->>DB: Save Enrollment + Completed status + exact response
        API->>DB: Commit transaction atomically
        API-->>Client: 201 Created + Location + response body
    else Existing key
        DB-->>API: Existing request hash and state
        alt Different payload hash (regardless of state)
            API-->>Client: 422 + idempotency.payload_mismatch
        else Matching payload hash
            alt State is Completed
                API-->>Client: Replay exact status/body/headers + Idempotent-Replayed: true
            else State is InProgress
                API-->>Client: 409 Conflict + Retry-After
            end
        end
    end
```

The idempotency claim is inserted in a short committed transaction before
running the command. The unique constraint serializes competing claims: a
concurrent request that loses the insert race reads the winner's record and
returns the appropriate InProgress conflict or completed replay. The aggregate
write and transition to `Completed`, including the response snapshot, are then
committed together in one local database transaction. A failure before that
commit must not leave a partially created Enrollment or a success-shaped
Completed record. An `InProgress` claim has a processing lease and owner token.
After lease expiry, a recovery attempt may atomically take ownership; the final
transaction must verify that token before committing. A stale worker whose
token was replaced must roll back. Because this enrollment operation has no
external side effect before the final local transaction, that guarded recovery
is safe. Deterministic RFC 9457 client errors discovered after the claim are
also saved as a `Completed` response without an aggregate mutation, so a retry
of the same intent does not rerun the domain command. No external gateway side
effect is part of the local aggregate transaction.

### `IdempotentRequests` table design

This table is stored in the same Enrollment database as the Enrollment
aggregate; it is not a shared cross-service table.

| Column | Type | Constraints / purpose |
|---|---|---|
| `Operation` | `varchar(160)` | Part of key scope, e.g. `POST:/api/v1/enrollments` |
| `IdempotencyKey` | `uuid` | Client-supplied key |
| `RequestPayloadHash` | `char(64)` | SHA-256 hex digest of the canonical request body |
| `State` | `varchar(16)` | `InProgress` or `Completed` |
| `ProcessingToken` | `uuid`, nullable | Current worker's ownership/fencing token while InProgress |
| `LeaseExpiresAtUtc` | `timestamp with time zone`, nullable | When another worker may attempt guarded recovery |
| `ResponseStatusCode` | `smallint`, nullable | Original completed HTTP status |
| `ResponseBody` | `text`, nullable | Exact serialized response body |
| `ResponseHeaders` | `json`, nullable | Replayable response headers, including `Location` |
| `CreatedAtUtc` | `timestamp with time zone` | Claim creation timestamp |
| `UpdatedAtUtc` | `timestamp with time zone` | Last state update |
| `ExpiresAtUtc` | `timestamp with time zone` | Default TTL boundary: `CreatedAtUtc + 24 hours` |

Primary/unique key: `PRIMARY KEY (Operation, IdempotencyKey)`. Do not reuse a
key for a different business intent. Expired records may be cleaned up after
the TTL; the 24-hour default must be documented for clients and operations.
The production store should use the database's native UTC timestamp type.

### Client key rule

Create the idempotency key once per business intent, before entering the retry
loop, and pass that same value through every attempt. Never generate a fresh
`Guid.NewGuid()` inside a method invoked by retries: each new key would look
like a new enrollment request and could create duplicates.

## RFC 9457 error mapping

All errors use `Content-Type: application/problem+json`. The JSON body contains
RFC 9457 fields `type`, `title`, `status`, `detail`, and `instance`, plus the
stable extensions `errorCode` and `traceId`. Validation may include an `errors`
object keyed by request field. `traceId` is the distributed trace correlation
identifier. Responses must not expose stack traces, secrets, database details,
or raw upstream response bodies.

| HTTP status | Condition | `errorCode` example | Client guidance |
|---|---|---|---|
| `400 Bad Request` | Malformed UUID, missing required value, invalid JSON/schema, or invalid page size/cursor | `validation.contract_violation` | Correct the request; do not retry unchanged |
| `404 Not Found` | Enrollment identifier does not exist | `enrollment.not_found` | Verify the identifier; do not retry unchanged |
| `409 Conflict` | Enrollment is already Cancelled, or the requested transition is not valid for current state | `enrollment.state_conflict` | Refresh state or resolve the conflict |
| `409 Conflict` | Same idempotency key is still `InProgress` | `idempotency.in_progress` | Retry after the supplied `Retry-After` delay with the same key and payload |
| `422 Unprocessable Content` | Well-formed request violates a domain invariant, or a key is reused with a different payload hash | `enrollment.invariant_violation` / `idempotency.payload_mismatch` | Correct the intent/payload; do not retry a mismatched key |
| `503 Service Unavailable` | Enrollment dependency/ACL is unavailable or times out | `integration.dependency_unavailable` | Retry with backoff and the same idempotency key |
| `502 Bad Gateway` | An upstream ACL response is invalid or cannot be translated safely | `integration.invalid_upstream_response` | Retry only if transient; include `traceId` when reporting |

The HTTP boundary translates domain and ACL failures centrally. It must not
convert every exception to `400`, return `200` with an error body, or forward
untrusted upstream problem bodies verbatim.
