using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Messaging;

internal sealed class EnrollmentOutboxPublisher : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EnrollmentOutboxPublisher> _logger;

    public EnrollmentOutboxPublisher(
        IServiceScopeFactory scopeFactory,
        ILogger<EnrollmentOutboxPublisher> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var publisher = scope.ServiceProvider
                    .GetRequiredService<EnrollmentOutboxBatchPublisher>();
                await publisher.PublishPendingAsync(stoppingToken);
            }
            catch (KafkaException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Kafka publish failed; pending Enrollment outbox messages will be retried.");
            }
            catch (KafkaDeliveryNotPersistedException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Kafka did not confirm persistence; pending Enrollment outbox messages will be retried.");
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(
                    exception,
                    "Database operation failed while processing Enrollment outbox messages; pending messages will be retried.");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }
}
