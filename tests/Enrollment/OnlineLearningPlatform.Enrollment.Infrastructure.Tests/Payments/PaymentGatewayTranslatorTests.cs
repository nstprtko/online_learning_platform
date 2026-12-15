using System.Globalization;
using OnlineLearningPlatform.Enrollment.Application.Payments;
using OnlineLearningPlatform.Enrollment.Domain.Enrollments;
using OnlineLearningPlatform.Enrollment.Domain.Exceptions;
using OnlineLearningPlatform.Enrollment.Infrastructure.Acl;
using EnrollmentAggregate =
    OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Tests.Payments;

public sealed class PaymentGatewayTranslatorTests
{
    [Fact]
    public void CheckoutRequest_MapsEnrollmentIdAndCourseTitleValueObject()
    {
        var oldCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var enrollmentId = Guid.Parse(
                "7c9e6679-7425-40de-944b-e07fc1f90ae7");
            var facade = new PaymentGatewayAclFacade();

            var request = facade.CreateCheckoutRequest(
                enrollmentId,
                "C# Fundamentals");

            Assert.Equal(
                enrollmentId,
                request.MerchantReference);
            Assert.Equal("C# Fundamentals", request.Description);
        }
        finally
        {
            CultureInfo.CurrentCulture = oldCulture;
        }
    }

    [Theory]
    [InlineData("approved", PaymentOutcomeStatus.Completed)]
    [InlineData("declined", PaymentOutcomeStatus.Rejected)]
    [InlineData("refunded", PaymentOutcomeStatus.RefundConfirmed)]
    public void Notification_MapsKnownProviderStatus(
        string providerStatus,
        PaymentOutcomeStatus expectedStatus)
    {
        var enrollmentId = Guid.NewGuid();
        var facade = new PaymentGatewayAclFacade();
        var notification = new PaymentNotificationDto(
            enrollmentId,
            providerStatus,
            true);

        var outcome = facade.TranslateNotification(notification);

        Assert.Equal(enrollmentId, outcome.EnrollmentId);
        Assert.Equal(expectedStatus, outcome.Status);
    }

    [Fact]
    public void Notification_WithInvalidSignature_ThrowsSpecifiedDomainException()
    {
        var enrollment = new EnrollmentAggregate(
            Guid.NewGuid(), Guid.NewGuid());
        var facade = new PaymentGatewayAclFacade();
        var notification = new PaymentNotificationDto(
            enrollment.Id,
            "approved",
            false);

        var exception = Assert.Throws<PaymentNotificationRejectedException>(
            () => facade.TranslateNotification(notification));

        Assert.Equal(
            "integration.invalid_upstream_response",
            exception.Code);
        Assert.True(enrollment.IsActive);
        Assert.True(enrollment.CanAccessCourse());
    }

    [Fact]
    public void Notification_WithUnknownStatus_IsRejectedWithoutStateChange()
    {
        var enrollment = new EnrollmentAggregate(
            Guid.NewGuid(), Guid.NewGuid());
        var facade = new PaymentGatewayAclFacade();
        var notification = new PaymentNotificationDto(
            enrollment.Id,
            "future-provider-state",
            true);

        var exception = Assert.Throws<PaymentNotificationRejectedException>(
            () => facade.TranslateNotification(notification));

        Assert.Equal(
            PaymentNotificationRejectedException.ErrorCode,
            exception.Code);
        Assert.True(enrollment.IsActive);
    }
}
