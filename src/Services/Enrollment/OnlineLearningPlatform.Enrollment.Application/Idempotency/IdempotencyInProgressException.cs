namespace OnlineLearningPlatform.Enrollment.Application.Idempotency;

public sealed class IdempotencyInProgressException : Exception
{
    public const string ErrorCode = "idempotency.in_progress";

    public IdempotencyInProgressException()
        : base("A request with this idempotency key is still in progress.")
    {
    }

    public string Code => ErrorCode;
    public int RetryAfterSeconds => 1;
}
