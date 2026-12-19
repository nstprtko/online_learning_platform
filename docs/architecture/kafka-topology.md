# Student Enrollment Kafka Topology

> **Implemented:** Enrollment writes events to its local transactional outbox
> and an Enrollment-owned background publisher sends them to Kafka.
> **Not implemented:** No other microservice consumes these events. StudentAccount
> and CourseCatalog consumer ideas remain text proposals below. FF-05 remains
> unchanged and authoritative.

The event payloads use only Enrollment fields documented today:
`enrollmentId`, `studentId`, `courseId`, the `Active`/`Cancelled` states, and a
cancellation `reason`. `source` is included when supplied. No price, quantity,
or payment data is invented.

## 1. Implemented Enrollment workflow

```mermaid
flowchart LR
    Client[Client] -->|POST create enrollment| Api[Enrollment API]
    Api -->|Valid request| CreateTx[Save Enrollment and EnrollmentCreated outbox row]
    CreateTx --> Created[HTTP 201 Created]
    CreateTx --> Outbox[Enrollment outbox publisher]

    Client -->|POST cancellation| CancelApi[Enrollment cancellation API]
    CancelApi --> State[Check Enrollment state]
    State -->|Active happy path| CancelTx[Save Cancelled state and EnrollmentCancelled outbox row]
    CancelTx --> Cancelled[HTTP 204 No Content]
    CancelTx --> Outbox
    State -->|Already Cancelled rejection| RejectTx[Save rejection response and EnrollmentCancellationRejected outbox row]
    RejectTx --> Rejected[HTTP 409 enrollment.state_conflict]
    RejectTx --> Outbox

    CreateTx -->|Same database transaction| EnrollmentDb[Enrollment and outbox rows]
    CancelTx -->|Same database transaction| EnrollmentDb
    RejectTx -->|Same idempotency transaction| EnrollmentDb
    Outbox -->|Publish after commit| Kafka[Kafka topic enrollment.enrollment-events.v1]
    Kafka --> Key[Message key equals partitionKey EnrollmentId]
    Kafka --> EventTypes[EnrollmentCreated EnrollmentCancelled EnrollmentCancellationRejected]
```

The producer sets the Kafka message key to the `EnrollmentId` aggregate ID.
Events for an enrollment therefore use the same partition key. Publication is
at least once: if Kafka acknowledges a message but the publisher cannot save
`PublishedAtUtc`, the pending outbox row is retried and may be delivered again.

## 2. Service integration description

1. A client starts the process with `POST /api/v1/enrollments` and an
   `Idempotency-Key`. Enrollment validates the request and stages its aggregate,
   idempotency response, and `EnrollmentCreated` outbox row in one database
   transaction. It returns `201 Created` after that transaction commits.
2. Cancelling an active Enrollment stages the cancelled aggregate,
   idempotency response, and `EnrollmentCancelled` outbox row in one
   transaction, then returns `204 No Content`.
3. Cancelling an already-cancelled Enrollment stages the saved `409` response
   and `EnrollmentCancellationRejected` outbox row in the existing idempotency
   transaction. The aggregate remains unchanged.
4. The Enrollment-owned `BackgroundService` polls pending outbox rows every
   two seconds. It publishes each serialized event to
   `enrollment.enrollment-events.v1`, with `Message.Key` set to the aggregate
   ID, and marks the row published only after Kafka confirms persistence.
5. If Kafka is unavailable, the outbox row stays pending and the publisher
   retries it. A crash after broker acknowledgement but before the database
   update can cause redelivery, so future consumers must deduplicate by
   `eventId`.

The HTTP response does not wait for Kafka. Enrollment-to-Kafka publishing is
owned by Enrollment Infrastructure; there are no Kafka consumers or
service-to-service Kafka calls in this implementation. The application owns
the outbox port, and Domain has no broker dependency. The outbox isolates the
Enrollment request path from broker availability; it does not replace the
HTTP contracts required by FF-05 for communication with other services.

| Topic | Producer | Partition Key | Consumer Groups (`group.id`) | `.dlq` topic and error handling |
|---|---|---|---|---|
| `enrollment.enrollment-events.v1` | Enrollment transactional outbox publisher; `EnrollmentCreated`, `EnrollmentCancelled`, `EnrollmentCancellationRejected` | `EnrollmentId` (`Guid`); `Message.Key` is the aggregate ID | None implemented. Candidate cross-service groups below are proposals only. | None implemented. A future consumer owns its own `.dlq` and commits the source offset only after the DLQ publish is acknowledged. |

### Cross-service consumer ideas — text proposal only

These are not current consumers and do not authorize a change to FF-05:

- A future `StudentAccount` consumer could maintain a local enrollment
  projection using a distinct group ID such as
  `student-account.enrollment-projection.v1`.
- A future `CourseCatalog` consumer could maintain a local per-course
  enrollment count using `course-catalog.enrollment-counts.v1`.
- If FF-05 and those service contracts are later revised, each consumer must
  write its own database and inbox record before manual Kafka commit
  (`EnableAutoCommit = false`). Malformed payloads should go to a consumer-owned
  `.dlq` topic before the source offset is committed.
- Candidate dead-letter topics are
  `student-account.enrollment-events.v1.dlq` and
  `course-catalog.enrollment-events.v1.dlq`; neither topic is currently created
  or consumed by Enrollment.

## 3. Event and data contracts

The following record shapes are the implemented Kafka payload contract. JSON
uses camel-case property names. `eventType` is the exact record/event name.
`correlationId` is a string containing the current W3C activity trace ID, or a
new UUID string if no activity exists when the outbox row is created.
`partitionKey` is always the `EnrollmentId`; it is also the Kafka message key.
`occurredOnUtc` is the UTC time of the business decision, not the later publish
time.

`status` and `currentStatus` are strings rather than strict enums so tolerant
readers can safely handle a future unknown value. The values emitted are
`Active` and `Cancelled`.

### `EnrollmentCreated`

```csharp
public sealed record EnrollmentCreated(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId,
    Guid PartitionKey,
    Guid EnrollmentId,
    Guid StudentId,
    Guid CourseId,
    string Status,
    string? Source);
```

```json
{
  "eventId": "c0a80101-0000-4000-8000-000000000001",
  "eventType": "EnrollmentCreated",
  "occurredOnUtc": "2026-12-19T17:00:00Z",
  "correlationId": "c0a80101-0000-4000-8000-000000000002",
  "partitionKey": "c0a80101-0000-4000-8000-000000000003",
  "enrollmentId": "c0a80101-0000-4000-8000-000000000003",
  "studentId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "courseId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
  "status": "Active",
  "source": "web"
}
```

### `EnrollmentCancelled`

```csharp
public sealed record EnrollmentCancelled(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId,
    Guid PartitionKey,
    Guid EnrollmentId,
    Guid StudentId,
    Guid CourseId,
    string Status,
    string CancellationReason);
```

```json
{
  "eventId": "c0a80101-0000-4000-8000-000000000011",
  "eventType": "EnrollmentCancelled",
  "occurredOnUtc": "2026-12-19T17:05:00Z",
  "correlationId": "c0a80101-0000-4000-8000-000000000012",
  "partitionKey": "c0a80101-0000-4000-8000-000000000003",
  "enrollmentId": "c0a80101-0000-4000-8000-000000000003",
  "studentId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "courseId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
  "status": "Cancelled",
  "cancellationReason": "No longer available"
}
```

### `EnrollmentCancellationRejected`

This event is emitted for a cancellation command against an already-cancelled
Enrollment. The API still returns `409 Conflict` with
`enrollment.state_conflict`; the event records the rejected attempt without
changing the aggregate.

```csharp
public sealed record EnrollmentCancellationRejected(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId,
    Guid PartitionKey,
    Guid EnrollmentId,
    Guid StudentId,
    Guid CourseId,
    string CurrentStatus,
    string RejectionCode,
    string AttemptedReason);
```

```json
{
  "eventId": "c0a80101-0000-4000-8000-000000000021",
  "eventType": "EnrollmentCancellationRejected",
  "occurredOnUtc": "2026-12-19T17:06:00Z",
  "correlationId": "c0a80101-0000-4000-8000-000000000022",
  "partitionKey": "c0a80101-0000-4000-8000-000000000003",
  "enrollmentId": "c0a80101-0000-4000-8000-000000000003",
  "studentId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "courseId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
  "currentStatus": "Cancelled",
  "rejectionCode": "enrollment.state_conflict",
  "attemptedReason": "Duplicate cancellation request"
}
```

### Future consumer dead-letter envelope — proposal only

No Enrollment consumer is implemented, so this envelope is not currently
produced. If a consumer is approved later, it can write this record to its own
`.dlq` topic. The raw invalid JSON is base64-encoded so the envelope remains
valid JSON.

```csharp
public sealed record EnrollmentEventDeadLetter(
    Guid DeadLetterId,
    DateTimeOffset FailedAtUtc,
    string ConsumerGroup,
    string SourceTopic,
    int SourcePartition,
    long SourceOffset,
    string MessageKey,
    string ErrorType,
    string ErrorMessage,
    string RawPayloadBase64);
```

Example properties are `sourceTopic: "enrollment.enrollment-events.v1"`,
`consumerGroup: "student-account.enrollment-projection.v1"`, the original
partition and offset, and the original message bytes encoded in
`rawPayloadBase64`. Do not replace malformed bytes with an empty or
success-shaped event.

## Proposed rules for future consumers

1. Set `Message.Key` to the event's `PartitionKey` (`EnrollmentId`).
2. Use `EnableAutoCommit = false`; call manual `Commit` only after
   `SaveChangesAsync()` succeeds.
3. Open a fresh dependency-injection scope per message in each
   `BackgroundService`.
4. Route deserialization errors to the consumer group's `.dlq`; commit the
   source offset only after the DLQ publish is acknowledged.
