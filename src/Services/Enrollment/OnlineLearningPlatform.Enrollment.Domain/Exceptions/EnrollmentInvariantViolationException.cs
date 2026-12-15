namespace OnlineLearningPlatform.Enrollment.Domain.Exceptions;

public sealed class EnrollmentInvariantViolationException : ArgumentException
{
    public const string ErrorCode = "enrollment.invariant_violation";

    public EnrollmentInvariantViolationException(string message)
        : base(message)
    {
    }

    public string Code => ErrorCode;
}
