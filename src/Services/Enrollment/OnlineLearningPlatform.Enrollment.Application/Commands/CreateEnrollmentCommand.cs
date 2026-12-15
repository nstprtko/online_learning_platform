namespace OnlineLearningPlatform.Enrollment.Application.Commands;

public sealed record CreateEnrollmentCommand(
    Guid StudentId,
    Guid CourseId,
    string? Source = null);
