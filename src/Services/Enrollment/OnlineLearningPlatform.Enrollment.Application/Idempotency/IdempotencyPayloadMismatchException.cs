namespace OnlineLearningPlatform.Enrollment.Application.Idempotency;

public sealed class IdempotencyPayloadMismatchException : Exception
{
    public const string ErrorCode = "idempotency.payload_mismatch";

    public IdempotencyPayloadMismatchException()
        : base("The idempotency key was already used with a different request.")
    {
    }

    public string Code => ErrorCode;
}
