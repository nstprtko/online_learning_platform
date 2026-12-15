## Chaos Simulator Calibration Report (AA Lab 6)

* **Team:** Anastasiia Prytyko
* **Generated at:** 04/12/2026, 18:49:54
* **Completed SRE Missions:** 3 / 3 (Mission 1: YES, Mission 2: YES, Mission 3: YES)

### Calibrated Pipeline Parameters (for `docs/architecture/resilience-policies.md`)

| Resilience Pipeline Parameter | `Invoicing -> Legacy ERP` (Mission 1) | `Ordering -> Payments.Api` (Missions 2 & 3) |
| :--- | :--- | :--- |
| **5-Layer Order** | `Fallback -> TotalTimeout -> Retry -> CB+Bulkhead -> AttemptTimeout` | `Fallback -> TotalTimeout -> Retry -> CB+Bulkhead -> AttemptTimeout` |
| **5. `AttemptTimeout`** | `1.5 s` | `2.0 s` |
| **4a. `Bulkhead` (`PermitLimit`)** | `35` slots | `40` slots |
| **4b. `Circuit Breaker`** | `FailureRatio: 50%`, `MinThroughput: 10`, `Break: 8.0 s` | `FailureRatio: 50%`, `MinThroughput: 10`, `Break: 8.0 s` |
| **3a. `Retry` (`MaxRetryAttempts`)** | `0` (exponential, `UseJitter = false`) | `3` (exponential, `BaseDelay = 1.0 s`, `UseJitter = true`) |
| **3b. `ShouldHandle`** | `502, 503, 504, 408, 429, Timeout` (FORBIDDEN: `400, 404, 422`) | `502, 503, 504, 408, 429, Timeout` (FORBIDDEN: `400, 404, 422`) |
| **3c. `Idempotency-Key`** | Passed from Command before `Retry` loop | Passed from Command before `Retry` loop (`0` double charges) |
| **2. `TotalRequestTimeout`** | `120.0 s` | `20.0 s` |
| **1. `Fallback` Strategy** | Store & Forward (`HTTP 202 PendingAccountingBooking`) | Controlled Fail Fast (`HTTP 503` + `Retry-After`) |