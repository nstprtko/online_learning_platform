namespace OnlineLearningPlatform.Enrollment.Application.Idempotency;

public interface IIdempotencyExecutor
{
    Task<IdempotencyExecutionResult> ExecuteAsync(
        string operation,
        Guid idempotencyKey,
        string canonicalRequest,
        Func<CancellationToken, Task<IdempotencyResponse>> execute,
        CancellationToken cancellationToken = default);
}
