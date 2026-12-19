namespace OnlineLearningPlatform.Enrollment.Infrastructure.Messaging;

internal sealed class KafkaDeliveryNotPersistedException : Exception
{
    public KafkaDeliveryNotPersistedException(string message)
        : base(message)
    {
    }
}
