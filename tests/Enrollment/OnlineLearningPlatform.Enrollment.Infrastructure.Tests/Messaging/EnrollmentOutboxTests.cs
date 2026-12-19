using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OnlineLearningPlatform.Enrollment.Infrastructure.Messaging;
using OnlineLearningPlatform.Enrollment.Infrastructure.Persistence;
using EnrollmentAggregate =
    OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Tests.Messaging;

public sealed class EnrollmentOutboxTests
{
    [Fact]
    public async Task RecordsCreateCancelAndRejectedEventsWithAggregatePartitionKey()
    {
        var options = new DbContextOptionsBuilder<EnrollmentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var dbContext = new EnrollmentDbContext(options);
        var outbox = new SqlEnrollmentEventOutbox(dbContext);
        var enrollment = new EnrollmentAggregate(
            Guid.NewGuid(), Guid.NewGuid(), "web");

        await outbox.RecordEnrollmentCreatedAsync(enrollment);
        enrollment.Cancel("No longer available");
        await outbox.RecordEnrollmentCancelledAsync(enrollment);
        await outbox.RecordCancellationRejectedAsync(
            enrollment,
            "enrollment.state_conflict",
            "Duplicate cancellation");
        await dbContext.SaveChangesAsync();

        var messages = await dbContext.OutboxMessages
            .OrderBy(message => message.EventType)
            .ToListAsync();

        Assert.Equal(3, messages.Count);
        Assert.All(messages, message =>
            Assert.Equal(enrollment.Id, message.PartitionKey));

        using var created = JsonDocument.Parse(
            messages.Single(message =>
                message.EventType == "EnrollmentCreated").Payload);
        Assert.Equal(
            enrollment.Id,
            created.RootElement.GetProperty("enrollmentId").GetGuid());
        Assert.Equal("web", created.RootElement.GetProperty("source").GetString());
        Assert.Equal(
            "EnrollmentCreated",
            created.RootElement.GetProperty("eventType").GetString());

        using var cancelled = JsonDocument.Parse(
            messages.Single(message =>
                message.EventType == "EnrollmentCancelled").Payload);
        Assert.Equal(
            "No longer available",
            cancelled.RootElement.GetProperty("cancellationReason").GetString());

        using var rejected = JsonDocument.Parse(
            messages.Single(message =>
                message.EventType == "EnrollmentCancellationRejected").Payload);
        Assert.Equal(
            "enrollment.state_conflict",
            rejected.RootElement.GetProperty("rejectionCode").GetString());
        Assert.Equal(
            "Cancelled",
            rejected.RootElement.GetProperty("currentStatus").GetString());
    }

    [Fact]
    public async Task MarksOutboxMessagePublishedOnlyAfterKafkaAcknowledgesIt()
    {
        var options = new DbContextOptionsBuilder<EnrollmentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var dbContext = new EnrollmentDbContext(options);
        var enrollment = new EnrollmentAggregate(Guid.NewGuid(), Guid.NewGuid());
        var outbox = new SqlEnrollmentEventOutbox(dbContext);
        await outbox.RecordEnrollmentCreatedAsync(enrollment);
        await dbContext.SaveChangesAsync();

        var producer = new RecordingKafkaProducer();
        var publisher = new EnrollmentOutboxBatchPublisher(dbContext, producer);

        var publishedCount = await publisher.PublishPendingAsync();
        var message = await dbContext.OutboxMessages.SingleAsync();

        Assert.Equal(1, publishedCount);
        Assert.Equal(
            EnrollmentKafkaTopics.EnrollmentEventsV1,
            producer.Topic);
        Assert.Equal(enrollment.Id, producer.PartitionKey);
        Assert.NotNull(message.PublishedAtUtc);
    }

    [Fact]
    public async Task LeavesOutboxMessagePendingWhenKafkaPublishFails()
    {
        var options = new DbContextOptionsBuilder<EnrollmentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var dbContext = new EnrollmentDbContext(options);
        var enrollment = new EnrollmentAggregate(Guid.NewGuid(), Guid.NewGuid());
        await new SqlEnrollmentEventOutbox(dbContext)
            .RecordEnrollmentCreatedAsync(enrollment);
        await dbContext.SaveChangesAsync();

        var publisher = new EnrollmentOutboxBatchPublisher(
            dbContext,
            new RecordingKafkaProducer(
                new InvalidOperationException("Kafka unavailable.")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => publisher.PublishPendingAsync());

        Assert.Null((await dbContext.OutboxMessages.SingleAsync()).PublishedAtUtc);
    }

    private sealed class RecordingKafkaProducer : IEnrollmentKafkaProducer
    {
        private readonly Exception? _exception;

        public RecordingKafkaProducer(Exception? exception = null)
        {
            _exception = exception;
        }

        public Guid PartitionKey { get; private set; }
        public string? Topic { get; private set; }

        public Task PublishAsync(
            string topic,
            Guid partitionKey,
            string payload,
            CancellationToken cancellationToken)
        {
            if (_exception is not null)
                return Task.FromException(_exception);

            Topic = topic;
            PartitionKey = partitionKey;
            return Task.CompletedTask;
        }
    }
}
