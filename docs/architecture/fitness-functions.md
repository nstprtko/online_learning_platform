# Architectural Fitness Functions

## Scope

These guards protect the architecture of the `OnlineLearningPlatform` repository:

- cooperating services: `OnlineLearningPlatform.Enrollment` and `OnlineLearningPlatform.CourseManagement`;
- domain aggregate: `OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment`;
- supporting domain aggregate: `OnlineLearningPlatform.CourseManagement.Domain.Courses.Course`;
- external boundary: `IEnrollmentPaymentGateway`, `PaymentAttempt`, `PaymentOutcome`, and the future `OnlineLearningPlatform.Enrollment.Infrastructure.Acl` adapter;
- network contract: `docs/contracts/openapi-enrollment.yaml`.

## Static fitness functions

| ID | Guard name | Scope (Layer / Namespace) | Verifiable rule (Technical predicate) | Mistake stopped | Verification tool |
|---|---|---|---|---|---|
| FF-01 | Domain technology purity | `OnlineLearningPlatform.*.Domain` | For every assembly in `OnlineLearningPlatform.*.Domain`, reflection must return no dependency on `OnlineLearningPlatform.*.Application`, `OnlineLearningPlatform.*.Infrastructure`, `OnlineLearningPlatform.*.Presentation`, `Microsoft.EntityFrameworkCore`, `Microsoft.AspNetCore`, `System.Net.Http`, or any message-broker package. | Domain types such as `Enrollment` or `Course` become coupled to a database, HTTP, UI, or broker API. | NetArchTest or ArchUnitNET in `CleanArchitectureGuardTests`; assembly metadata. |
| FF-02 | Aggregate invariant encapsulation | `OnlineLearningPlatform.Enrollment.Domain.Enrollments`, `OnlineLearningPlatform.CourseManagement.Domain.Courses` | Every entity, aggregate, and Value Object in `*.Domain` has no public property setter. In particular, `Enrollment.Id`, `Enrollment.StudentId`, `Enrollment.CourseId`, and `Enrollment.IsActive` may change only through `Enrollment` methods; `Course.Id`, `Course.Title`, `Course.Description`, and `Course.IsPublished` may change only through `Course` methods. The predicates must prove: empty `StudentId` or `CourseId` is rejected, `Enrollment.Cancel()` rejects already-cancelled enrollments and makes `IsActive == false`, `Enrollment.CanAccessCourse()` is true only for an active enrollment, and `Course.Publish()` requires a description and at least one `CourseContent`. | A developer or AI assignment bypasses invariants by setting `IsActive`, `Course.IsPublished`, or another aggregate state directly. | NetArchTest public-property-setter analysis plus domain unit tests for the Enrollment and Course invariants. |
| FF-03 | Application isolation and CQRS encapsulation | `OnlineLearningPlatform.*.Application`, `OnlineLearningPlatform.*.Application.*.*` | No assembly in `OnlineLearningPlatform.*.Application` may reference `*.Infrastructure` or `*.Presentation`. All types whose names end in `CommandHandler` or `QueryHandler` must be non-public; generated tests must prefer `internal sealed` in C#. Presentation controllers may depend on application input services but may not inherit from handlers or inject infrastructure repository implementations. | Presentation or infrastructure is leaked into Application, and an externally accessible handler bypasses an application use-case boundary. | Project-reference checks and NetArchTest namespace/type visibility tests in `CleanArchitectureGuardTests`. |
| FF-04 | Anti-Corruption Layer boundary | `OnlineLearningPlatform.Enrollment.Infrastructure.Acl`, external `*Dto`, `*Request`, and `*Response` types | The communication adapter and every foreign integration model in `OnlineLearningPlatform.Enrollment.Infrastructure.Acl` must be non-public/internal. Foreign types must not appear in signatures of `IEnrollmentPaymentGateway`, `OnlineLearningPlatform.Enrollment.Application`, or `OnlineLearningPlatform.Enrollment.Domain`. `IEnrollmentPaymentGateway.StartPaymentAsync` and `ReadPaymentNotificationAsync` may expose only `PaymentAttempt`, `PaymentOutcome`, or domain/application types. | Raw payment-gateway fields, DTOs, or response records leak through `IEnrollmentPaymentGateway` into Enrollment Domain or Application. | NetArchTest plus reflection checks for type visibility and method parameter/return namespaces. |
| FF-05 | Microservice isolation | `src/Services/*`, solution project references, and service databases/schemas | No project or namespace may contain a direct `ProjectReference`, C# `using`, import, or namespace dependency from `OnlineLearningPlatform.Enrollment` to `OnlineLearningPlatform.CourseManagement`, `OnlineLearningPlatform.CourseCatalog`, or `OnlineLearningPlatform.StudentAccount`, or from one service to another. Communication must use HTTP and `docs/contracts/openapi-enrollment.yaml`. No service database/schema may share tables, create cross-service `FOREIGN KEY` constraints, or contain cross-service `JOIN` queries. | A monorepo solution becomes a distributed monolith through direct project references, entity imports, shared tables, or cross-service joins. | Solution/project graph test plus NetArchTest namespace dependencies, database migration review, and SQL metadata check reporting zero cross-service foreign keys. |

## Dynamic fitness functions

| ID | Guard name | Scope / Boundary | Verifiable rule and numeric threshold | Tool, execution time, and violation |
|---|---|---|---|---|
| FF-06 | OpenAPI 3.1 contract compliance | `/api/v1/enrollments/*` in `OnlineLearningPlatform.Enrollment.Presentation` | 100% of HTTP responses and requests against `/api/v1/enrollments/*` match `docs/contracts/openapi-enrollment.yaml`: status codes, required fields, UUID formats, `hasAccess` boolean, Enrollment status enum, three request schema constraints, and `application/problem+json` ProblemDetails responses. | WebApplicationFactory/Spectral/Pact contract tests in CI; an unmatched request/response or schema mismatch blocks build and Docker image publication. |
| FF-07 | Enrollment network SLO and idempotency | `POST /api/v1/enrollments` and repeat calls with the same `Idempotency-Key` | The authorization/enrollment POST must have p95 response time `< 400 ms`, HTTP 5xx share `< 0.5%` in a rolling five-minute window, and `0` duplicate enrollments when the same request and `Idempotency-Key` are repeated. | OpenTelemetry/Prometheus continuously in production, plus load and repeated-call integration tests; exceeding a threshold raises an SLO alert and/or opens the circuit breaker. |

## Guard placement

```mermaid
flowchart TB
    subgraph Enrollment["Enrollment Microservice"]
        EPresentation["Presentation\nOnlineLearningPlatform.Enrollment.Presentation"]
        EApplication["Application\nEnrollStudentService / CancelEnrollmentService / CheckCourseAccessService"]
        EDomain["Domain\nEnrollment aggregate"]
        EAcl["Infrastructure.Acl\nIEnrollmentPaymentGateway adapter"]
    end

    subgraph CourseManagement["Course Management Microservice"]
        CDomain["Domain\nCourse aggregate"]
        CApplication["Application\nCourse use cases"]
    end

    Contract["FF-06\nOpenAPI 3.1 contract\nopenapi-enrollment.yaml"]
    SLO["FF-07\np95 < 400 ms\n5xx < 0.5%\n0 duplicate operations"]

    EPresentation -->|FF-03 input boundary| EApplication
    EApplication -->|FF-01 / FF-02 domain boundary| EDomain
    EApplication -->|FF-04 ACL port only| EAcl
    EPresentation <-->|FF-06 contract traffic| Contract
    Contract <-->|FF-07 network SLO| SLO
    EApplication -->|FF-05 no direct project/database dependency| CApplication
    CApplication -->|FF-01 / FF-02| CDomain

    style Contract fill:#dff4ff,stroke:#1570a0
    style SLO fill:#fff2cc,stroke:#b7791f
```

## AI and developer instructions

- Never add a project reference or namespace import between `OnlineLearningPlatform.Enrollment.*` and another `OnlineLearningPlatform.*` microservice.
- Never put infrastructure, EF Core, ASP.NET, `System.Net.Http`, or broker types in any `*.Domain` assembly.
- Keep `Enrollment` and `Course` state private and change it only through aggregate methods.
- Keep `IEnrollmentPaymentGateway`, `PaymentAttempt`, `PaymentOutcome`, and all external `*Dto`/`*Request`/`*Response` models isolated from Domain and Application.
- Generate `CleanArchitectureGuardTests` directly from FF-01 through FF-05. Assert architectural boundaries and public APIs, not private helper method names.
- Implement network behavior only from `docs/contracts/openapi-enrollment.yaml`.

## OpenAPI contract versioning and compatibility policy

1. **Versioning strategy:** Major versions are in the URI path, starting with `/api/v1/enrollments/...`.
2. **Rule for `v1`:** Only backward-compatible changes are allowed in `/api/v1/`: optional request fields with safe defaults, new response fields, and new sub-resources.
3. **No in-place breaking changes:** Renaming or changing field types, removing response fields, adding required request fields or headers, and making validation stricter are forbidden in `/api/v1/`. Use `/api/v2/` and an Expand-Contract migration instead.
4. **Tolerant Reader:** Consumers ignore unknown response fields, define private DTO records containing only required fields, and map unknown enum/status values to a safe default.
5. **Request vs. response:** Request models use `additionalProperties: false`; response consumers must tolerate additional properties.
