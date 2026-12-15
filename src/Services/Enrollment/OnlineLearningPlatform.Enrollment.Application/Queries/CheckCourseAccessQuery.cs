namespace OnlineLearningPlatform.Enrollment.Application.Queries;

public sealed record CheckCourseAccessQuery(Guid StudentId, Guid CourseId);
