# Copilot instructions

Read [`../AGENTS.md`](../AGENTS.md) before changing code. The architecture source of truth is:

- `docs/architecture/fitness-functions.md` for FF-01–FF-07.
- `docs/contracts/openapi-enrollment.yaml` for the Enrollment HTTP contract.
- `docs/architecture/rest-and-error-catalog.md` for Enrollment API states, error codes, and idempotency.
- `docs/architecture/context-map.md` and its linked diagrams for bounded-context and ACL mappings.
- `docs/architecture/aggregate_desighn.md` and `docs/architecture/enrollment_state.md` for aggregate design and state transitions.
- `docs/architecture/resilience-policies.md` for the future Payment Gateway resilience boundary and explicit provider-contract gaps.

Follow the Spec-driven testing workflow and verification commands in `AGENTS.md`. Keep Clean Architecture dependencies inward, implement CQRS writes through tracked aggregates/domain methods and reads through no-tracking DTO projections, and keep public aggregate setters absent. Application owns ACL ports; all provider-specific DTOs, translators, facades, and adapters remain internal to Infrastructure.Acl. Never infer an undocumented provider contract, cross-service dependency, state transition, or API behavior.
