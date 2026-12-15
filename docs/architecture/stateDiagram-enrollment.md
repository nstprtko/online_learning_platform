# Enrollment State Diagram

```mermaid
stateDiagram-v2
    [*] --> Active: construct with valid student and course IDs
    Active --> Cancelled: Cancel(reason)
    Cancelled --> Cancelled: Cancel rejected / enrollment.state_conflict
```

Active enrollments grant course access. Cancelled enrollments do not. The
existing REST contract specifies no reactivation, general update, or delete
transition; do not infer one from this diagram.
