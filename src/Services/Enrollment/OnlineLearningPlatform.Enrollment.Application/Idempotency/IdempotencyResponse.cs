namespace OnlineLearningPlatform.Enrollment.Application.Idempotency;

public sealed record IdempotencyResponse(
    int StatusCode,
    string ContentType,
    string? Body,
    IReadOnlyDictionary<string, string> Headers);

public sealed record IdempotencyExecutionResult(
    IdempotencyResponse Response,
    bool Replayed);
