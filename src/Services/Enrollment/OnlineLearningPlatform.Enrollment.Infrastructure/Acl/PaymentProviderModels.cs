namespace OnlineLearningPlatform.Enrollment.Infrastructure.Acl;

internal sealed record PaymentCheckoutRequestDto(
    Guid MerchantReference,
    string Description);

internal sealed record PaymentNotificationDto(
    Guid MerchantReference,
    string Status,
    bool SignatureVerified);

internal readonly record struct CourseTitle(string Value)
{
    public override string ToString() => Value;
}
