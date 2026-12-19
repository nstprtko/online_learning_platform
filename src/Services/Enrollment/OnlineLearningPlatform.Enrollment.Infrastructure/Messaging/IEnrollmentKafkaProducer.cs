namespace OnlineLearningPlatform.Enrollment.Infrastructure.Messaging;

internal interface IEnrollmentKafkaProducer
{
    Task PublishAsync(
        string topic,
        Guid partitionKey,
        string payload,
        CancellationToken cancellationToken);
}
