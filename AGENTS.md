# Repository Architecture Instructions

This repository is a microservice-style .NET solution. The source specifications live in:

- `docs/architecture/fitness-functions.md`
- `docs/contracts/openapi-enrollment.yaml`
- `docs/architecture/context-map.md`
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
