namespace OnlineLearningPlatform.Enrollment.Application.Contracts;

public sealed record EnrollmentDto(
    Guid EnrollmentId,
    Guid StudentId,
    Guid CourseId,
    string Status,
    bool CanAccessCourse,
    string? CancellationReason);
