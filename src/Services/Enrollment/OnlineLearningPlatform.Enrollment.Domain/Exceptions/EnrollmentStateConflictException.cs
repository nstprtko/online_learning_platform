namespace OnlineLearningPlatform.Enrollment.Domain.Exceptions;

public sealed class EnrollmentStateConflictException : InvalidOperationException
{
    public const string ErrorCode = "enrollment.state_conflict";

    public EnrollmentStateConflictException(string message)
        : base(message)
    {
    }

    public string Code => ErrorCode;
}
