# Enrollment Payment Gateway Resilience

## Scope and boundaries

This design covers the **Enrollment bounded context's outbound Payment Gateway
ACL** only. The existing context map names the port
`IEnrollmentPaymentGateway`, with `StartPaymentAsync` and
`ReadPaymentNotificationAsync`; it does not define a Payment microservice or a
provider HTTP route. The provider endpoint, wire format, authentication, and
ACL translation remain owned by the future Enrollment Infrastructure adapter
and must come from the selected provider contract. This document does not
invent those details or change the Enrollment OpenAPI paths.

The port belongs to Enrollment Application, the adapter belongs in
`OnlineLearningPlatform.Enrollment.Infrastructure.Acl`, and the resilience
pipeline is configured at that outbound adapter/client boundary. No resilience
policy belongs in the Enrollment Domain or Presentation controller. Keep the
existing service/database boundaries: Enrollment calls the external Payment
Gateway through its ACL; it does not share data or call another context's
domain types.

The current checkout has no `IEnrollmentPaymentGateway` source interface,
`PaymentAttempt`/`PaymentOutcome` models, Enrollment Infrastructure project,
or outbound HTTP call. The context map specifies the port as an architectural
target. Consequently this file is the resilience specification; there is no
runtime pipeline to claim as implemented. Add the policy when that adapter and
provider contract are introduced, and preserve the port's existing method
names and domain/application result types. `StartPaymentAsync` must receive the
business-intent idempotency key before any retry begins.

## Five-layer pipeline

The primary call is `Enrollment -> IEnrollmentPaymentGateway.StartPaymentAsync`.
Its provider route is **not specified in the current repository**; the ACL must
map this port operation to the provider's documented authorization operation.
The order below is the required outside-to-inside order.

```mermaid
flowchart LR
    Enrollment["OnlineLearningPlatform.Enrollment.Application"]
    Port["IEnrollmentPaymentGateway.StartPaymentAsync"]
    subgraph Pipeline["Outbound resilience pipeline (outside → inside)"]
        Fallback["1. Fallback<br/>Controlled fail-fast; no fake authorization"]
        Total["2. Total request timeout<br/>16 s"]
        Retry["3. Retry + exponential backoff + full jitter<br/>At most 3 retries; same Idempotency-Key"]
        Isolation["4. Circuit Breaker + Bulkhead<br/>50% / 30 s / min 5 / break 2 s<br/>4 permits / queue 0"]
        Attempt["5. Attempt timeout<br/>2 s per HTTP attempt"]
        Fallback --> Total --> Retry --> Isolation --> Attempt
    end
    Provider["External Payment Gateway<br/>provider route configured by ACL"]
    Enrollment --> Port --> Fallback
    Attempt --> Provider
    Provider -. "502, 503, 504, 408, 429; timeout/network failure" .-> Retry
    Key["Idempotency-Key created once<br/>for this payment intent"]
    Key -. "same key + same request body on every try" .-> Retry
```

### Timeout budget

Configuration for this Enrollment ACL call:

- `AttemptTimeout = 2 seconds`
- `MaxRetryAttempts = 3`, so at most four HTTP attempts
- Exponential backoff upper bounds with `BaseDelay = 1 second` and full jitter:
  attempt 1: 0–1 s; attempt 2: 0–2 s; attempt 3: 0–4 s
- `TotalRequestTimeout = 16 seconds`

The bound uses the maximum jitter delay, not the expected random delay:

```text
16 s > (3 retries + 1 initial attempt) × 2 s + (1 s + 2 s + 4 s)
16 s > 8 s + 7 s
16 s > 15 s
```

This leaves one second of margin for pipeline overhead. The bulkhead has no
queue, so a saturated call fails immediately rather than consuming the total
budget waiting for a permit. The total timeout includes all attempts and
backoff pauses. The HTTP client's own timeout must be disabled or set longer
than the pipeline budget so it cannot preempt retries.

### Retry and idempotency rules

Retry only these transient responses:

- `408 Request Timeout`, `429 Too Many Requests`, `502 Bad Gateway`,
  `503 Service Unavailable`, and `504 Gateway Timeout`.
- Per-attempt timeout, network failures, and connection failures.

Retry at this one direct ACL boundary only. Use exponential backoff with full
jitter, capped at the listed 1/2/4-second windows, and no more than three
retries. Do not retry:

- `400`, `401`, `403`, `404`, `409`, or `422` responses.
- Enrollment validation or invalid state transitions.
- `idempotency.payload_mismatch` or an upstream idempotency-key conflict.
- Any other non-transient Problem Details response.

Preserve the existing Enrollment error codes documented in
[`rest-and-error-catalog.md`](./rest-and-error-catalog.md):
`validation.contract_violation`, `enrollment.not_found`,
`enrollment.state_conflict`, `enrollment.invariant_violation`,
`idempotency.in_progress`, `idempotency.payload_mismatch`,
`integration.dependency_unavailable`, and
`integration.invalid_upstream_response`. In particular, a `409` idempotency
conflict remains a business/integration response and must not be retried.
Translate upstream errors through the ACL; do not expose raw upstream bodies.

For each logical payment start, create one UUID idempotency key before entering
the retry pipeline and bind it to the exact operation and payload
(`enrollmentId`, `courseTitle`, and payment-intent identity). Every attempt uses
the same key and byte-equivalent business payload. A later, distinct payment
intent gets a new key. Never call `Guid.NewGuid()` in the retried HTTP-send
delegate. The documented `IEnrollmentPaymentGateway.StartPaymentAsync`
signature currently has no key parameter; before enabling automatic POST
retries, extend its application-level call contract to pass the key explicitly
without changing the port name or leaking provider DTOs into Application or
Domain. The provider's contract must support this idempotency behavior.

## Circuit breaker and bulkhead

Both controls are isolated to the Enrollment-to-Payment-Gateway ACL client;
they are not shared with other outbound dependencies.

| Setting | Value | Behavior |
|---|---:|---|
| Sampling duration | 30 seconds | Rolling sample window for transient dependency failures |
| Minimum throughput | 5 calls | Do not evaluate/open until at least five calls are sampled |
| Failure ratio | 50% | Open when at least half the sampled calls fail transiently |
| Break duration | 2 seconds | Reject calls while open, then allow one half-open probe |
| Bulkhead permits | 4 concurrent calls | Isolates gateway calls from unrelated Enrollment work |
| Bulkhead queue | 0 | Reject immediately when all four permits are occupied |

Only the transient failures in the Retry list count toward the breaker.
Business statuses such as `400`, `404`, `409`, and `422` neither retry nor
contribute to opening the circuit. While Open, the breaker fails fast with a
broken-circuit result; the outer Fallback maps it to the honest
`integration.dependency_unavailable` outcome. On a successful Half-Open probe,
the circuit returns to Closed. A failed probe reopens it for another break
duration. Permit saturation also enters the local Fallback without queueing.

## Outage flow and fallback

```mermaid
flowchart TD
    Healthy["Closed / healthy"]
    Call["Enrollment calls IEnrollmentPaymentGateway.StartPaymentAsync"]
    Attempt["Attempt through ACL<br/>2 s attempt timeout"]
    Transient{"502 / 503 / 504 / 408 / 429,<br/>timeout, or network failure?"}
    Retry{"Retries remain?<br/>max 3"}
    SameKey["Retry with same Idempotency-Key<br/>and same business payload"]
    Count["Circuit samples transient failure"]
    Threshold{"At least 5 samples in 30 s<br/>and failure ratio >= 50%?"}
    Open["Open"]
    Fast["Fail fast: BrokenCircuitException (0 ms)"]
    Bulkhead["Bulkhead full<br/>4 permits, queue 0"]
    Fallback["Local controlled fallback"]
    Unavailable["integration.dependency_unavailable<br/>503 + application/problem+json + Retry-After"]
    Wait["Wait 2 s BreakDuration"]
    Probe["Half-Open: admit one probe"]
    ProbeOk{"Probe succeeds?"}
    Closed["Closed / recovered"]
    Business["Business response: 400 / 404 / 409 / 422<br/>including idempotency conflicts"]
    Preserve["Do not retry; preserve business error"]

    Healthy --> Call --> Attempt
    Attempt --> Transient
    Transient -- Yes --> Count --> Threshold
    Threshold -- No --> Retry
    Retry -- Yes --> SameKey --> Attempt
    Retry -- No --> Fallback
    Threshold -- Yes --> Open
    Open --> Fast --> Fallback
    Call -. "no permit available" .-> Bulkhead --> Fallback
    Fallback --> Unavailable
    Open --> Wait --> Probe --> ProbeOk
    ProbeOk -- Yes --> Closed
    ProbeOk -- No --> Open
    Transient -- No; business 4xx --> Business --> Preserve
    Preserve --> Closed
```

The payment fallback is controlled fail-fast, not a stale success, decline, or
store-and-forward authorization. It must not return `IsAuthorized = true`, mark
an Enrollment as paid/active because the gateway was unreachable, or convert an
outage into a card-declined business result. The application receives the
existing `integration.dependency_unavailable` failure; an HTTP boundary that
surfaces it uses `503 Service Unavailable`, `application/problem+json`, and a
`Retry-After` hint. A real gateway decline and an invalid state/key conflict
remain their distinct business outcomes.

## Repository references and verification status

- Context-map port and ownership: [`context-map.md`](./context-map.md).
- Existing error-code catalog: [`rest-and-error-catalog.md`](./rest-and-error-catalog.md).
- Enrollment API contract (not changed by this outbound ACL design):
  [`openapi-enrollment.yaml`](../contracts/openapi-enrollment.yaml).
- Current application entry point:
  [`Program.cs`](../../src/Services/Enrollment/OnlineLearningPlatform.Enrollment.Presentation/Program.cs).
- Current Enrollment application behavior tests:
  [`UnitTest1.cs`](../../tests/Enrollment/OnlineLearningPlatform.Enrollment.Application.Tests/UnitTest1.cs).
- Current aggregate tests:
  [`UnitTest1.cs`](../../tests/Enrollment/OnlineLearningPlatform.Enrollment.Domain.Tests/UnitTest1.cs).
- Enrollment local launch profile: port `5167`, in
  [`launchSettings.json`](../../src/Services/Enrollment/OnlineLearningPlatform.Enrollment.Presentation/Properties/launchSettings.json).

The current tests verify Enrollment creation, cancellation, and domain
invariants; none exercise a gateway ACL because no such runtime adapter exists
in this checkout. When the adapter/provider contract is added, add deterministic
fake-HTTP tests for transient retry and stable idempotency key, one-attempt
business errors, timeout, circuit-open fail-fast/half-open recovery, bulkhead
saturation, and the controlled unavailable fallback. No external gateway
should be called by tests.
