# Repository Architecture Instructions

This repository is a microservice-style .NET solution. The source specifications live in:

- `docs/architecture/fitness-functions.md`
- `docs/contracts/openapi-enrollment.yaml`
- `docs/architecture/context-map.md`
- `docs/architecture/aggregates-and-invariants.md`
- `docs/architecture/stateDiagram-enrollment.md`
- `docs/architecture/aggregate_desighn.md`
- `docs/architecture/enrollment_state.md`

Before implementation or refactoring, follow the architectural fitness functions in `docs/architecture/fitness-functions.md`.

## Hard architecture rules

- FF-01: No `OnlineLearningPlatform.*.Domain` assembly may reference Application, Infrastructure, Presentation, EF Core, ASP.NET, HTTP, or messaging packages.
- FF-02: `OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment` and `OnlineLearningPlatform.CourseManagement.Domain.Courses.Course` must expose no public mutable setters. Preserve aggregate invariants through methods.
- FF-03: `OnlineLearningPlatform.*.Application` must not reference Infrastructure or Presentation. Public handlers are forbidden; classes ending in `CommandHandler` or `QueryHandler` must be `internal sealed`.
- FF-04: Types in `OnlineLearningPlatform.Enrollment.Infrastructure.Acl` and foreign `*Dto`, `*Request`, and `*Response` integration models must be internal. They must not leak into Application or Domain ports. In particular, `IEnrollmentPaymentGateway` exposes `PaymentAttempt` and `PaymentOutcome`, not raw payment-provider DTOs.
- FF-05: Never add direct project references or namespace imports between microservices in `src/Services/*`. Never share tables or add cross-service foreign keys or joins.

## Contract rules

- Implement HTTP APIs from `docs/contracts/openapi-enrollment.yaml`, not from inferred CRUD models.
- `/api/v1/` is immutable for breaking changes. Only backward-compatible changes may be added under `v1`.
- Request objects require `additionalProperties: false` and explicit `required` arrays.
- Preserve UUID formats and JSON Schema limits.
- Use `application/problem+json` and the shared ProblemDetails `errorCode` field for HTTP errors.
- Attach `Idempotency-Key: UUID` to every POST operation.
- POST operations must prevent duplicate execution when the same idempotency key is repeated.

## Tolerant Reader rules

- Ignore unknown JSON fields in responses.
- Define private, minimal consumer DTO records rather than sharing provider or server models.
- Parse unknown status values safely; never deserialize response status text directly into a strict enum without a safe default branch.

## Verification

- Add NetArchTest or ArchUnitNET architecture tests for FF-01 through FF-05.
- Add contract tests for FF-06 against `docs/contracts/openapi-enrollment.yaml`.
- Verify FF-07 thresholds: p95 `< 400 ms`, HTTP 5xx `< 0.5%` over five minutes, and zero duplicate operations.

## Architecture specification map

- `docs/architecture/fitness-functions.md` is the authoritative list of FF-01–FF-07 predicates and thresholds.
- `docs/contracts/openapi-enrollment.yaml` is the public Enrollment API contract, including UUIDs, validation limits, pagination, status codes, response shapes, and required idempotency headers.
- `docs/architecture/rest-and-error-catalog.md` defines the Enrollment Active/Cancelled REST behavior, RFC 9457 error codes, idempotency transaction rules, and cursor ordering.
- `docs/architecture/context-map.md` and its linked diagrams define service ownership and the Payment Gateway ACL port/mappings.
- `docs/architecture/aggregate_desighn.md` and `docs/architecture/enrollment_state.md` link the domain design and state diagrams; compare them with the REST catalog and OpenAPI before implementing transitions.
- `docs/architecture/resilience-policies.md` defines future Payment Gateway resilience behavior and explicitly identifies unspecified provider contract details. Do not invent a provider route, wire format, authentication scheme, or domain transition.

## Implementation boundaries

- Follow Clean Architecture dependencies: Presentation calls Application use cases; Application owns ports and depends on Domain; Infrastructure implements Application ports. Domain must remain independent of Application, Infrastructure, Presentation, web, persistence, and messaging frameworks.
- Use CQRS: write use cases load tracked aggregates, call domain methods, and persist the aggregate; query use cases project directly to Application DTOs without tracking. Do not return mutable aggregates from read endpoints.
- Keep aggregate state immutable to callers: no public setters on entities, aggregates, or Value Objects. Enforce state transitions and invariants inside domain methods and leave state unchanged when a transition is rejected.
- Keep handlers named `*CommandHandler` or `*QueryHandler` `internal sealed`. Public Application services are input boundaries, not handlers exposed to Presentation.
- Keep ACL ports in Application and provider models, translators, facades, and adapters in `Enrollment.Infrastructure.Acl`. ACL/provider models must be internal and must not appear in Domain/Application port signatures. Treat unknown provider statuses as rejected notifications; never expose raw provider payloads.
- Use `CultureInfo.InvariantCulture` for any specified integration date/number serialization. If the mapping or format is not specified, stop and request the contract instead of guessing.
- Keep each microservice's projects, namespaces, database tables, foreign keys, and queries within its own bounded context. Cross-service communication uses documented HTTP contracts only.
- Validate request bodies against the OpenAPI constraints, reject unknown request fields, return RFC 9457 `application/problem+json` errors with `errorCode`, and preserve the `/api/v1` compatibility rules.
- Create each `Idempotency-Key` once per business intent before retries. Reuse it with the same payload for every retry; store the request claim and response snapshot in the aggregate's service database and commit completed response plus aggregate changes atomically.

## Spec-driven testing workflow

1. Read the relevant architecture docs, referenced diagrams, and API contract; report conflicts or missing requirements before coding.
2. Add focused tests for the specified business outcome or boundary first. Prefer real domain aggregates, production adapters/translators, and API-level behavior over mocks.
3. Implement the smallest change that makes those tests pass. Keep domain, application, presentation, persistence, and ACL responsibilities in their prescribed layers.
4. Run the focused test project while iterating, then run all documented solution checks and inspect the final diff. Do not keep deliberate mutation tests or mutations in production code.

Run these commands from the repository root:

```sh
dotnet restore OnlineLearningPlatform.slnx
dotnet build OnlineLearningPlatform.slnx --no-restore
dotnet test OnlineLearningPlatform.slnx --no-build
dotnet test tests/Architecture/OnlineLearningPlatform.Architecture.Tests/OnlineLearningPlatform.Architecture.Tests.csproj
dotnet test tests/Enrollment/OnlineLearningPlatform.Enrollment.Contract.Tests/OnlineLearningPlatform.Enrollment.Contract.Tests.csproj
```

FF-07 local repeated-call tests are verification evidence for the test environment only. They do not establish production p95 or five-minute 5xx SLO compliance; report production SLOs only when runtime telemetry supports the claim.
