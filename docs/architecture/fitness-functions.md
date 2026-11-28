# Task 1: Design of architectural fitness functions

## Stage 1: Guards for layer purity and the domain model inside a microservice

| ID | Guard name | Scope (Layer / Namespace) | Verifiable rule (Technical predicate) | What AI / developer mistake does it stop? | Verification tool |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **FF-01** | Domain technological purity | `OnlineLearningPlatform.*.Domain` | No type in `*.Domain` may depend on `*.Application`, `*.Infrastructure`, `*.Presentation`, `Microsoft.EntityFrameworkCore`, `Microsoft.AspNetCore`, `System.Net.Http`, or `Confluent.Kafka`. | AI adds EF Core `[Table]`/`[Column]` attributes, HTTP clients, or Kafka types directly onto domain aggregates. | `NetArchTest.Rules` (xUnit) |
| **FF-02** | Invariant encapsulation in aggregates and Value Objects | `OnlineLearningPlatform.*.Domain` (`Payment`, `Purchase`, `QuizAttempt`, `Lesson`, `LearningProgress`, `Certificate`, `Money`, `PaymentCard`, `PassingScore`, `Duration`) | No entity, aggregate, or Value Object in `*.Domain` may expose a property with `public set` (`MethodAttributes.Public` on `SetMethod`, excluding `init` on records). | AI generates `public string Status { get; set; }`, letting controllers bypass `ProcessPayment()`, `SubmitQuiz()`, or `IssueCertificate()` invariants. | `NetArchTest.Rules` + Reflection |
| **FF-03** | Application layer isolation & CQRS encapsulation | `OnlineLearningPlatform.*.Application` | `*.Application` has zero dependencies on `*.Infrastructure` or `*.Presentation`. All `*CommandHandler` and `*QueryHandler` classes must be `internal sealed`. | Controllers bypass input ports to inject repositories directly, or handlers depend on EF Core `DbContext`. | `NetArchTest.Rules` (xUnit) |
| **FF-04** | Anti-Corruption Layer (ACL) boundary tightness | `OnlineLearningPlatform.Payment.Infrastructure.Acl` | All external gateway types (`GatewayChargeRequestDto`, `GatewayChargeResponseDto`, `GatewayModelTranslator`, `BankGatewayHttpAdapter`) must be `internal` and never appear in `*.Application` ports (`IPaymentGatewayPort`) or `*.Domain`. | Foreign gateway status codes (`"14"`, `"51"`) or raw card DTO fields leak into `PaymentService` or `Payment`. | `NetArchTest.Rules` (xUnit) |

---

## Stage 2: Guards for autonomy between microservices and dynamic functions

### 1. Cross-service isolation (`FF-05`)

| ID | Guard name | Scope | Verifiable rule (Technical predicate) | What AI / developer mistake does it stop? | Verification tool |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **FF-05** | Autonomy between microservices in code and database | `src/Services/*` (`Payment`, `Learning`, `Assessment`, `ProgressCertification`) and database schemas | No microservice project (`OnlineLearningPlatform.<ServiceA>.*`) may reference namespaces or assemblies of another microservice (`OnlineLearningPlatform.<ServiceB>.*`). Cross-schema `FOREIGN KEY` constraints and SQL `JOIN`s between service schemas are forbidden (`sys.foreign_keys` across schemas = `0`). | AI adds a `<ProjectReference>` between two services in the same `.sln` or writes a cross-schema `JOIN` instead of using HTTP/OpenAPI contracts or events. | `NetArchTest.Rules` + SQL schema check |

### 2. Dynamic & contract fitness functions (`FF-06` – `FF-07`)

| ID | Guard name | Protected boundary & type | Verifiable condition and SLO threshold | Execution & failure action |
| :--- | :--- | :--- | :--- | :--- |
| **FF-06** | OpenAPI 3.1 contract compliance | `Payment` HTTP API (`/api/v1/payments/*`) — Atomic + Dynamic + Triggered | `100%` of HTTP requests, status codes (`200`, `400`, `404`, `409`, `422`, `503`), JSON fields, Value Object constraints, and `ProblemDetails` payloads must match `docs/contracts/openapi-payments.yaml`. | Runs in CI (`WebApplicationFactory` + OpenAPI schema validator); any mismatch fails the build. |
| **FF-07** | Network performance, reliability & idempotency | Synchronous calls to `POST /api/v1/payments/authorizations` — Holistic + Dynamic + Continuous | Response latency `p95 < 400 ms`, HTTP `5xx` error rate `< 0.5%` over a 5-minute window, and `0` duplicate charges when retrying with the same `Idempotency-Key` UUID. | Verified in integration/load tests and monitored via OpenTelemetry/Prometheus; triggers alerts and Circuit Breaker on breach. |

### 3. Placement of Guards (`FF-01` – `FF-06`)

```mermaid
flowchart TB
    subgraph Consumer["Consumer Service (e.g. Enrollment / Progress & Certification)"]
        C_App["Application / HTTP Client Adapter"]
    end

    subgraph PaymentService["Payment Microservice (OnlineLearningPlatform.Payment.*)"]
        direction TB
        Pres["Presentation (PaymentsController)<br/>FF-06: OpenAPI 3.1 contract check"]
        App["Application (PaymentService, IPaymentGatewayPort)<br/>FF-03: No Infrastructure ref; internal sealed handlers"]
        Dom["Domain (Payment, Purchase, Money, PaymentCard)<br/>FF-01: Pure C# (no EF/ASP.NET)<br/>FF-02: No public set"]
        Infra["Infrastructure (PaymentDbContext, ACL)<br/>FF-04: internal Gateway*Dto & Translator"]

        Pres --> App
        App --> Dom
        Infra --> App
        Infra --> Dom
    end

    C_App -- "FF-05: No direct C# ref or cross-schema DB JOIN<br/>FF-06: HTTP /api/v1/payments/* (OpenAPI 3.1)" --> Pres
```