namespace OnlineLearningPlatform.Enrollment.Application.Queries;

public sealed record EnrollmentQuery(
    Guid? StudentId,
    Guid? CourseId,
    string? Status,
    int PageSize,
    Guid? After);
