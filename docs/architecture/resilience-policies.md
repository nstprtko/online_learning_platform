## Chaos Simulator Calibration Report (AA Lab 6)

* **Team:** Project Team
* **Generated at:** 07/12/2026, 13:32:20
* **Completed SRE Missions:** 3 / 3 (Mission 1: YES, Mission 2: YES, Mission 3: YES)

### Calibrated Pipeline Parameters (for `docs/architecture/resilience-policies.md`)

| Resilience Pipeline Parameter | `Invoicing -> Legacy ERP` (Mission 1) | `Ordering -> Payments.Api` (Missions 2 & 3) |
| :--- | :--- | :--- |
| **5-Layer Order** | `Fallback -> TotalTimeout -> Retry -> CB+Bulkhead -> AttemptTimeout` | `Fallback -> TotalTimeout -> Retry -> CB+Bulkhead -> AttemptTimeout` |
| **5. `AttemptTimeout`** | `2.0 s` | `2.0 s` |
| **4a. `Bulkhead` (`PermitLimit`)** | `20` slots | `40` slots |
| **4b. `Circuit Breaker`** | `FailureRatio: 50%`, `MinThroughput: 10`, `Break: 8.0 s` | `FailureRatio: 50%`, `MinThroughput: 5`, `Break: 8.0 s` |
| **3a. `Retry` (`MaxRetryAttempts`)** | `2` (exponential, `UseJitter = false`) | `2` (exponential, `BaseDelay = 1.0 s`, `UseJitter = true`) |
| **3b. `ShouldHandle`** | `502, 503, 504, 408, 429, Timeout` (FORBIDDEN: `400, 404, 422`) | `502, 503, 504, 408, 429, Timeout` (FORBIDDEN: `400, 404, 422`) |
| **3c. `Idempotency-Key`** | Passed from Command before `Retry` loop | Passed from Command before `Retry` loop (`0` double charges) |
| **2. `TotalRequestTimeout`** | `10.0 s` | `10.0 s` |
| **1. `Fallback` Strategy** | Store & Forward (`HTTP 202 PendingAccountingBooking`) | Controlled Fail Fast (`HTTP 503` + `Retry-After`) |

---

## 5-Layer resilience pipeline 

Timeout budget: `TotalRequestTimeout` (`10.0 s`) > `3 * 2.0 s` (`AttemptTimeout`) + `3.0 s` (`Backoff`) = `9.0 s`.

```mermaid
flowchart LR
    A["Caller<br/>Idempotency-Key before Retry"] --> L1["1. Fallback<br/>503 + Retry-After"] --> L2["2. TotalTimeout<br/>10.0 s"] --> L3["3. Retry + Jitter<br/>Max 2, Base 1s<br/>OK: 5xx/408/429/Timeout<br/>No: 400/404/422"] --> L4["4. CB + Bulkhead<br/>50% / Min 5 / 8s<br/>40 slots"] --> L5["5. AttemptTimeout<br/>2.0 s"] --> B["Payment API<br/>POST /api/v1/payments/authorizations"]
```

## Circuit breaker & Fallback flow 

```mermaid
sequenceDiagram
    participant Client
    participant Adapter
    participant Retry
    participant CB
    participant API as Payment API

    Client->>Adapter: POST /authorizations (Key K1)
    Adapter->>Retry: Call (Key K1)
    Retry->>CB: Try 1
    CB->>API: POST /authorizations (Key K1)
    API-->>CB: 503 / Timeout
    CB-->>Retry: Fail (CB opens: Min 5, 50% -> OPEN 8s)
    Retry->>CB: Try 2 (same Key K1)
    CB-->>Retry: BrokenCircuitException (0 ms)
    Retry-->>Adapter: Stop retry
    Adapter-->>Client: 503 + Retry-After

    Note over CB,API: After 8s -> HALF-OPEN
    Client->>Adapter: POST /authorizations (Key K2)
    Adapter->>CB: Probe
    CB->>API: POST /authorizations (Key K2)
    alt OK
        API-->>CB: 200 OK
        CB-->>Client: CLOSED -> 200 OK
    else Fail
        API-->>CB: 503 / Timeout
        CB-->>Client: OPEN (8s) -> 503
    end
```