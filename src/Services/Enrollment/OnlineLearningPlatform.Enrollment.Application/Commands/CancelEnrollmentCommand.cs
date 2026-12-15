namespace OnlineLearningPlatform.Enrollment.Application.Commands;

public sealed record CancelEnrollmentCommand(Guid EnrollmentId, string Reason);
