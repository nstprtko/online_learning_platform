using OnlineLearningPlatform.Enrollment.Application.Payments;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Acl;

internal sealed class PaymentGatewayAclFacade
{
    public PaymentCheckoutRequestDto CreateCheckoutRequest(
        Guid enrollmentId,
        string courseTitle) =>
        PaymentGatewayTranslator.ToCheckoutRequest(enrollmentId, courseTitle);

    public PaymentOutcome TranslateNotification(
        PaymentNotificationDto notification) =>
        PaymentGatewayTranslator.ToPaymentOutcome(notification);
}
