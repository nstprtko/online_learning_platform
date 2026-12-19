namespace OnlineLearningPlatform.Enrollment.Infrastructure.Persistence;

internal sealed class EnrollmentOutboxMessage
{
    public Guid Id { get; set; }
    public required string EventType { get; set; }
    public Guid PartitionKey { get; set; }
    public required string Payload { get; set; }
    public DateTimeOffset OccurredOnUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
}
