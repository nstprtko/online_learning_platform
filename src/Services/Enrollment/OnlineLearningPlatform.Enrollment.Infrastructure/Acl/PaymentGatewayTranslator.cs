using OnlineLearningPlatform.Enrollment.Application.Payments;
using OnlineLearningPlatform.Enrollment.Domain.Exceptions;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Acl;

internal static class PaymentGatewayTranslator
{
    public static PaymentCheckoutRequestDto ToCheckoutRequest(
        Guid enrollmentId,
        string courseTitle)
    {
        var title = new CourseTitle(courseTitle);
        return new PaymentCheckoutRequestDto(
            enrollmentId,
            title.ToString());
    }

    public static PaymentOutcome ToPaymentOutcome(
        PaymentNotificationDto notification)
    {
        if (!notification.SignatureVerified)
        {
            throw new PaymentNotificationRejectedException(
                "The payment notification signature is invalid.");
        }

        var status = notification.Status?.ToLowerInvariant() switch
        {
            "approved" => PaymentOutcomeStatus.Completed,
            "declined" => PaymentOutcomeStatus.Rejected,
            "refunded" => PaymentOutcomeStatus.RefundConfirmed,
            _ => throw new PaymentNotificationRejectedException(
                "The payment notification has an unknown status.")
        };

        return new PaymentOutcome(notification.MerchantReference, status);
    }
}
