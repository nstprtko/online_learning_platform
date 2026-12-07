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

## Idempotency for Enrollment writes

Both Enrollment write operations use the same idempotency mechanism:
`POST /api/v1/enrollments` and
`POST /api/v1/enrollments/{enrollmentId}/cancellations`. The client creates an
`Idempotency-Key` UUID once per business intent, before any retry loop. The
service hashes the canonical request body with SHA-256 and scopes uniqueness to
the operation/route plus key. Thus a key used for creation does not collide
with a key used for cancellation. A cancellation replay returns the original
`204` response; a new key against an already Cancelled Enrollment remains a
state conflict, not a successful duplicate cancellation.

![Enrollment idempotency sequence diagram](./enrollment-idempotency-sequence.svg)

The claim insert commits in a short transaction before running the command, so
the unique constraint arbitrates concurrent requests and makes the winner's
`InProgress` row visible. The loser reads that row: a different request hash
gets `422`; a matching request while work is active gets `409` and
`Retry-After`; a matching completed request replays the saved response without
calling the domain logic again. If the first response is lost, the client's
next bounded attempt follows the Completed-retry path.

The aggregate write and transition to `Completed`, including the response
snapshot, must commit together in one local database transaction. A failure
before that commit must not leave a partially created Enrollment or a
success-shaped Completed record. An `InProgress` claim has a processing lease
and owner token. After lease expiry, recovery may atomically take ownership;
the final transaction must verify that token before committing, and a stale
worker must roll back. This guarded recovery is safe because Enrollment
creation has no external side effect before the final local transaction.
Deterministic RFC 9457 client errors discovered after the claim are also saved
as `Completed` responses without an aggregate mutation, so a retry of the same
intent does not rerun the domain command.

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
| `ResponseHeaders` | `json`, nullable | Allowlisted replayable headers, such as `Location`; exclude hop-by-hop and request-specific headers |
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
