using System.Diagnostics;
using System.Text.Json;
using OnlineLearningPlatform.Enrollment.Application.Events;
using OnlineLearningPlatform.Enrollment.Infrastructure.Persistence;
using EnrollmentEntity =
    OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Messaging;

internal sealed class SqlEnrollmentEventOutbox : IEnrollmentEventOutbox
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly EnrollmentDbContext _dbContext;

    public SqlEnrollmentEventOutbox(EnrollmentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task RecordEnrollmentCreatedAsync(
        EnrollmentEntity enrollment,
        CancellationToken cancellationToken = default)
    {
        var occurredOnUtc = DateTimeOffset.UtcNow;
        var message = new EnrollmentCreated(
            Guid.NewGuid(),
            nameof(EnrollmentCreated),
            occurredOnUtc,
            GetCorrelationId(),
            enrollment.Id,
            enrollment.Id,
            enrollment.StudentId,
            enrollment.CourseId,
            "Active",
            enrollment.Source);

        Add(message.EventId, message.EventType, message.PartitionKey,
            occurredOnUtc, message);
        return Task.CompletedTask;
    }

    public Task RecordEnrollmentCancelledAsync(
        EnrollmentEntity enrollment,
        CancellationToken cancellationToken = default)
    {
        var occurredOnUtc = DateTimeOffset.UtcNow;
        var cancellationReason = enrollment.CancellationReason ??
            throw new InvalidOperationException(
                "A cancelled Enrollment must have a cancellation reason.");
        var message = new EnrollmentCancelled(
            Guid.NewGuid(),
            nameof(EnrollmentCancelled),
            occurredOnUtc,
            GetCorrelationId(),
            enrollment.Id,
            enrollment.Id,
            enrollment.StudentId,
            enrollment.CourseId,
            "Cancelled",
            cancellationReason);

        Add(message.EventId, message.EventType, message.PartitionKey,
            occurredOnUtc, message);
        return Task.CompletedTask;
    }

    public Task RecordCancellationRejectedAsync(
        EnrollmentEntity enrollment,
        string rejectionCode,
        string attemptedReason,
        CancellationToken cancellationToken = default)
    {
        var occurredOnUtc = DateTimeOffset.UtcNow;
        var message = new EnrollmentCancellationRejected(
            Guid.NewGuid(),
            nameof(EnrollmentCancellationRejected),
            occurredOnUtc,
            GetCorrelationId(),
            enrollment.Id,
            enrollment.Id,
            enrollment.StudentId,
            enrollment.CourseId,
            "Cancelled",
            rejectionCode,
            attemptedReason);

        Add(message.EventId, message.EventType, message.PartitionKey,
            occurredOnUtc, message);
        return Task.CompletedTask;
    }

    private void Add<TPayload>(
        Guid id,
        string eventType,
        Guid partitionKey,
        DateTimeOffset occurredOnUtc,
        TPayload payload)
        where TPayload : notnull =>
        _dbContext.OutboxMessages.Add(new EnrollmentOutboxMessage
        {
            Id = id,
            EventType = eventType,
            PartitionKey = partitionKey,
            Payload = JsonSerializer.Serialize(payload, JsonOptions),
            OccurredOnUtc = occurredOnUtc,
            CreatedAtUtc = occurredOnUtc
        });

    private static string GetCorrelationId() =>
        Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("D");

    private sealed record EnrollmentCreated(
        Guid EventId,
        string EventType,
        DateTimeOffset OccurredOnUtc,
        string CorrelationId,
        Guid PartitionKey,
        Guid EnrollmentId,
        Guid StudentId,
        Guid CourseId,
        string Status,
        string? Source);

    private sealed record EnrollmentCancelled(
        Guid EventId,
        string EventType,
        DateTimeOffset OccurredOnUtc,
        string CorrelationId,
        Guid PartitionKey,
        Guid EnrollmentId,
        Guid StudentId,
        Guid CourseId,
        string Status,
        string CancellationReason);

    private sealed record EnrollmentCancellationRejected(
        Guid EventId,
        string EventType,
        DateTimeOffset OccurredOnUtc,
        string CorrelationId,
        Guid PartitionKey,
        Guid EnrollmentId,
        Guid StudentId,
        Guid CourseId,
        string CurrentStatus,
        string RejectionCode,
        string AttemptedReason);
}
