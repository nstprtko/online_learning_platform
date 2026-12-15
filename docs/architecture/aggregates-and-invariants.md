# Aggregates and Invariants

## Enrollment

`Enrollment` is the aggregate root for a student's enrollment in a course.
Its identifiers and state have private setters; callers change state only
through aggregate methods.

- Construction rejects empty student and course identifiers with
  `enrollment.invariant_violation`.
- A new enrollment is Active and grants course access.
- Cancellation requires an Active enrollment, records the supplied reason,
  changes the state to Cancelled, and removes course access.
- A second cancellation is rejected with `enrollment.state_conflict` and does
  not change aggregate state.
- The REST contract does not define general Update or Delete operations.

See `aggregate_desighn.md`, `enrollment_state.md`, and the Enrollment aggregate
in `src/Services/Enrollment/OnlineLearningPlatform.Enrollment.Domain`.
