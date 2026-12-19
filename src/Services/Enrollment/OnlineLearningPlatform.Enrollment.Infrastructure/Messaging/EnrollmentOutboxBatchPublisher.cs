using Microsoft.EntityFrameworkCore;
using OnlineLearningPlatform.Enrollment.Infrastructure.Persistence;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Messaging;

internal sealed class EnrollmentOutboxBatchPublisher
{
    private const int BatchSize = 50;
    private readonly EnrollmentDbContext _dbContext;
    private readonly IEnrollmentKafkaProducer _producer;

    public EnrollmentOutboxBatchPublisher(
        EnrollmentDbContext dbContext,
        IEnrollmentKafkaProducer producer)
    {
        _dbContext = dbContext;
        _producer = producer;
    }

    public async Task<int> PublishPendingAsync(
        CancellationToken cancellationToken = default)
    {
        var messages = await _dbContext.OutboxMessages
            .Where(message => message.PublishedAtUtc == null)
            .OrderBy(message => message.CreatedAtUtc)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            await _producer.PublishAsync(
                EnrollmentKafkaTopics.EnrollmentEventsV1,
                message.PartitionKey,
                message.Payload,
                cancellationToken);
            message.PublishedAtUtc = DateTimeOffset.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return messages.Count;
    }
}
