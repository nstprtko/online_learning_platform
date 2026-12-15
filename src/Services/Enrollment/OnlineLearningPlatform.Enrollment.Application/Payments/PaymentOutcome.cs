namespace OnlineLearningPlatform.Enrollment.Application.Payments;

public enum PaymentOutcomeStatus
{
    Completed,
    Rejected,
    RefundConfirmed
}

public sealed record PaymentOutcome(
    Guid EnrollmentId,
    PaymentOutcomeStatus Status);
