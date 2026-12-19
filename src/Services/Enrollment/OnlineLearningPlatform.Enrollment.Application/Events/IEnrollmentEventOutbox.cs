using EnrollmentEntity =
    OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Application.Events;

public interface IEnrollmentEventOutbox
{
    Task RecordEnrollmentCreatedAsync(
        EnrollmentEntity enrollment,
        CancellationToken cancellationToken = default);

    Task RecordEnrollmentCancelledAsync(
        EnrollmentEntity enrollment,
        CancellationToken cancellationToken = default);

    Task RecordCancellationRejectedAsync(
        EnrollmentEntity enrollment,
        string rejectionCode,
        string attemptedReason,
        CancellationToken cancellationToken = default);
}
