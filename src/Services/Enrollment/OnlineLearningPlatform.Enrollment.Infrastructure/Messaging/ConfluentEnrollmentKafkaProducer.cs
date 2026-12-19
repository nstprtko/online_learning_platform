using Confluent.Kafka;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Messaging;

internal sealed class ConfluentEnrollmentKafkaProducer : IEnrollmentKafkaProducer,
    IDisposable
{
    private readonly IProducer<string, string> _producer;

    public ConfluentEnrollmentKafkaProducer(string bootstrapServers)
    {
        var config = new ProducerConfig
        {
            BootstrapServers = bootstrapServers,
            EnableIdempotence = true,
            Acks = Acks.All
        };
        _producer = new ProducerBuilder<string, string>(config).Build();
    }

    public async Task PublishAsync(
        string topic,
        Guid partitionKey,
        string payload,
        CancellationToken cancellationToken)
    {
        var delivery = await _producer.ProduceAsync(
            topic,
            new Message<string, string>
            {
                Key = partitionKey.ToString("D"),
                Value = payload
            },
            cancellationToken);

        if (delivery.Status != PersistenceStatus.Persisted)
        {
            throw new KafkaDeliveryNotPersistedException(
                $"Kafka did not confirm persistence for partition key '{partitionKey}'.");
        }
    }

    public void Dispose() => _producer.Dispose();
}
