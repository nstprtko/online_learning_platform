using OnlineLearningPlatform.Enrollment.Application.Contracts;
using OnlineLearningPlatform.Enrollment.Application.Queries;

namespace OnlineLearningPlatform.Enrollment.Application.Interfaces;

public interface IEnrollmentQueries
{
    Task<EnrollmentDto?> GetByIdAsync(
        Guid enrollmentId,
        CancellationToken cancellationToken = default);

    Task<EnrollmentPageDto> ListAsync(
        EnrollmentQuery query,
        CancellationToken cancellationToken = default);

    Task<bool> HasAccessAsync(
        Guid studentId,
        Guid courseId,
        CancellationToken cancellationToken = default);
}
