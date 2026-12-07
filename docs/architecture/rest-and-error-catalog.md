# Task 1: REST resource catalog, state machine transitions and the execution architecture of Idempotency-Key

## Stage 1: Translating the state machine (stateDiagram) and CQRS commands/queries into a catalog of REST endpoints


### 1. REST endpoint catalog 

| Microservice | HTTP method and URI path (`/api/v1/...`) | CQRS command / query | Initial -> target state | Success code | Safe? | Idempotent? |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `Payment` | `POST /api/v1/payments/authorizations` | `AuthorizePaymentCommand` | `None -> Initiated -> Completed / Rejected` | `201 Created` (`Location` header) | No | Yes (via `Idempotency-Key`) |
| `Payment` | `GET /api/v1/payments/{paymentId}` | `GetPaymentStatusQuery` | Read-only (`Initiated` / `Completed` / `Rejected` / `RefundPending` / `Refunded`) | `200 OK` | Yes | Yes (by definition) |
| `Payment` | `POST /api/v1/payments/{paymentId}/refund-requests` | `RequestRefundCommand` | `Completed -> RefundPending` | `202 Accepted` | No | Yes (via `Idempotency-Key`) |
| `Payment` | `POST /api/v1/payments/{paymentId}/refund-confirmations` | `ConfirmRefundCommand` | `RefundPending -> Refunded` | `200 OK` | No | Yes (via `Idempotency-Key`) |
| `Payment` | `GET /api/v1/payments` | `ListPaymentsQuery` | Read-only collection query | `200 OK` | Yes | Yes (by definition) |
| `Progress & Certification` | `POST /api/v1/certificates/issuances` | `IssueCertificateCommand` | `Eligible -> Issued` | `201 Created` (`Location` header) | No | Yes (via `Idempotency-Key`) |
| `Progress & Certification` | `GET /api/v1/students/{studentId}/progress` | `GetLearningProgressQuery` | Read-only progress state | `200 OK` | Yes | Yes (by definition) |

### 2. Collection query, pagination, and API style choice

- **Endpoint:** `GET /api/v1/payments`
- **Paging strategy:** **Keyset / Cursor pagination** (ordered by `CreatedAtUtc DESC, PaymentId DESC` so new records do not shift pages during reads).
- **Allowed query parameters:** `cursor`, `pageSize` (default `20`, maximum `100`), `status` (`Initiated`, `Completed`, `Rejected`, `RefundPending`, `Refunded`), `purchaseId`, and `sort` (`createdAt:desc`, `createdAt:asc`).
- **Response envelope example:**

```json
{
  "items": [
    {
      "paymentId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
      "purchaseId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
      "amount": 150.00,
      "currency": "PLN",
      "status": "Completed"
    }
  ],
  "pageSize": 20,
  "hasNextPage": true,
  "nextCursor": "eyJjcmVhdGVkQXQiOiIyMDI2LTEyLTA3VDEwOjAwOjAwWiIsImlkIjoiYTFiMmMzZDQtZTVmNi03ODkwLWFiY2QtZWYxMjM0NTY3ODkwIn0="
}
```

- **When to use gRPC or GraphQL instead of REST:** Consider **gRPC** for high-frequency internal microservice-to-microservice calls needing strict protobuf schemas and low-latency binary transport, and **GraphQL** when a frontend/BFF needs to fetch nested data across multiple read views in a single query without over-fetching.

---

## Stage 2: Execution specification of the server-side `Idempotency-Key` mechanism

Target operation: `POST /api/v1/payments/authorizations`

### 1. Sequence diagram

```mermaid
sequenceDiagram
    participant Client
    participant API as Payment API
    participant DB as Payment DB
    participant Handler

    Client->>API: POST /api/v1/payments/authorizations (Idempotency-Key)
    API->>API: Compute SHA-256 RequestPayloadHash
    API->>DB: Find (IdempotencyKey, RequestPath)

    alt Path 1: New key
        API->>DB: Insert InProgress + RequestPayloadHash
        API->>Handler: Run AuthorizePaymentCommand
        Handler->>DB: SQL TX: Save Payment + set Completed & saved JSON
        API-->>Client: 201 Created + JSON response
    else Path 2: Retry after success (matching hash)
        API-->>Client: 201 Created + Idempotent-Replayed: true + saved JSON
    else Path 3: Parallel race (Status == InProgress)
        API-->>Client: 409 Conflict + Retry-After: 2
    else Path 4: Parameter swap (hash mismatch)
        API-->>Client: 422 Unprocessable Entity (idempotency.payload_mismatch)
    end
```

### 2. `IdempotentRequests` data model

Stored in the `payments` schema and committed in the same SQL transaction as `payments.Payments`:

| Column | Data type | Key / Constraint |
| :--- | :--- | :--- |
| `IdempotencyKey` | `uniqueidentifier` | Primary Key (`IdempotencyKey`, `RequestPath`) |
| `RequestPath` | `nvarchar(200)` | Primary Key (`IdempotencyKey`, `RequestPath`) |
| `RequestPayloadHash` | `char(64)` | SHA-256 hash of request body |
| `Status` | `nvarchar(20)` | `InProgress` \| `Completed` |
| `ResponseStatusCode` | `int` | Nullable while `InProgress` |
| `ResponseBodyJson` | `nvarchar(max)` | Nullable while `InProgress` |
| `CreatedAtUtc` | `datetime2` | Creation timestamp |
| `ExpiresAtUtc` | `datetime2` | TTL (`CreatedAtUtc + 24h`) |

### 3. Client-side key generation rule

Create or pass the deterministic `Idempotency-Key` in the calling service **before** starting a retry loop (tied to the command/purchase attempt). Never call `Guid.NewGuid()` inside a method invoked by a retry policy, or each retry will generate a new key and cause duplicate charges.