# Project Architecture Constitution

## 1. Architecture specifications
Before generating or modifying code, read the relevant architecture specifications:
- `docs/architecture/aggregates-and-invariants.md` — Domain aggregates (`Payment`, `Purchase`, `QuizAttempt`, `Lesson`, `LearningProgress`, `Certificate`), Value Objects (`Money`, `PaymentCard`, `PassingScore`, `Duration`), and domain invariants.
- `docs/architecture/context-map.md` — Bounded contexts, subdomain classifications, and Anti-Corruption Layer (ACL) boundaries.
- `docs/architecture/fitness-functions.md` — Automated architecture guards (`FF-01`–`FF-07`).
- `docs/contracts/openapi-payments.yaml` — Contract-First OpenAPI 3.1 specification for the Payment microservice (`/api/v1/payments/*`).

## 2. Hard prohibitions (Enforced by `FF-01`–`FF-05`)
- **Domain purity (`FF-01`):** Never add references or attributes from `*.Application`, `*.Infrastructure`, `*.Presentation`, `Microsoft.EntityFrameworkCore`, `Microsoft.AspNetCore`, `System.Net.Http`, or `Confluent.Kafka` inside `OnlineLearningPlatform.*.Domain`.
- **Invariant encapsulation (`FF-02`):** Never use `public set` on entities, aggregates, or Value Objects in `*.Domain`. All state transitions must go through explicit domain methods (e.g., `ProcessPayment()`, `RequestRefund()`, `SubmitQuiz()`, `IssueCertificate()`).
- **Application isolation (`FF-03`):** Never reference `*.Infrastructure` or `*.Presentation` from `*.Application`. Declare all `*CommandHandler` and `*QueryHandler` classes as `internal sealed`.
- **ACL boundary (`FF-04`):** Keep all external gateway DTOs and adapters (`GatewayChargeRequestDto`, `GatewayChargeResponseDto`, `GatewayModelTranslator`, `BankGatewayHttpAdapter`) `internal` inside `OnlineLearningPlatform.Payment.Infrastructure.Acl`. Never leak them into `*.Application` ports (`IPaymentGatewayPort`) or `*.Domain`.
- **Service isolation (`FF-05`):** Never add direct `<ProjectReference>` or namespace dependencies between microservices in `src/Services/*`. Never create cross-schema `FOREIGN KEY` constraints or SQL `JOIN`s across service schemas.

## 3. Contract-first & Backward compatibility (`FF-06`–`FF-07`)
- **OpenAPI 3.1 compliance (`FF-06`):** Generate Payment controllers, DTOs, and HTTP clients strictly from `docs/contracts/openapi-payments.yaml`. Require `Idempotency-Key` (UUID) on all `POST` endpoints and return RFC 9457 `ProblemDetails` (with `errorCode`) for error responses.
- **No breaking changes in `/api/v1/`:** Never rename fields, change types, remove response properties, or add new required request fields in `/api/v1/`. Use `/api/v2/` with Expand–Contract for breaking changes.
- **Tolerant Reader:** HTTP clients consuming `/api/v1/payments/*` must ignore unknown JSON response properties, use minimal internal adapter DTOs, and map status strings with a safe fallback branch.
- **SLO targets (`FF-07`):** Synchronous payment authorization calls must maintain `p95 < 400 ms`, HTTP `5xx < 0.5%`, and `0` duplicate charges per `Idempotency-Key`.

## 4. Verification before completing work
After making code changes, run the test suite and architecture guard tests before responding:
```bash
dotnet test
```