namespace OnlineLearningPlatform.Enrollment.Application.Payments;

public interface IEnrollmentPaymentGateway
{
    Task<PaymentAttempt> StartPaymentAsync(
        Guid enrollmentId,
        string courseTitle,
        CancellationToken cancellationToken);

    Task<PaymentOutcome> ReadPaymentNotificationAsync(
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken);
}
