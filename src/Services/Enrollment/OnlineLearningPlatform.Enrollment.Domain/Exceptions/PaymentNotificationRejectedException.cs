namespace OnlineLearningPlatform.Enrollment.Domain.Exceptions;

public sealed class PaymentNotificationRejectedException : Exception
{
    public const string ErrorCode = "integration.invalid_upstream_response";

    public PaymentNotificationRejectedException(string message)
        : base(message)
    {
    }

    public string Code => ErrorCode;
}
