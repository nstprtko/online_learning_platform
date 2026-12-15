namespace OnlineLearningPlatform.Enrollment.Infrastructure.Idempotency;

internal sealed class IdempotencyRequest
{
    public required string Operation { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string RequestPayloadHash { get; set; }
    public required string State { get; set; }
    public Guid? ProcessingToken { get; set; }
    public DateTimeOffset? LeaseExpiresAtUtc { get; set; }
    public int? ResponseStatusCode { get; set; }
    public string? ResponseBody { get; set; }
    public string? ResponseHeaders { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
}
