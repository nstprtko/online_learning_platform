namespace OnlineLearningPlatform.Enrollment.Domain.Exceptions;

public sealed class EnrollmentNotFoundException : Exception
{
    public const string ErrorCode = "enrollment.not_found";

    public EnrollmentNotFoundException(Guid enrollmentId)
        : base($"Enrollment with ID '{enrollmentId}' was not found.")
    {
    }

    public string Code => ErrorCode;
}