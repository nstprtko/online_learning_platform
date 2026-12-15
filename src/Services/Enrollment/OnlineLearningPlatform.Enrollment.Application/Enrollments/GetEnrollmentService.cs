using OnlineLearningPlatform.Enrollment.Application.Contracts;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;

namespace OnlineLearningPlatform.Enrollment.Application.Enrollments;

public sealed class GetEnrollmentService
{
    private readonly IEnrollmentQueries _queries;

    public GetEnrollmentService(IEnrollmentQueries queries)
    {
        _queries = queries;
    }

    public Task<EnrollmentDto?> ExecuteAsync(
        Guid enrollmentId,
        CancellationToken cancellationToken = default) =>
        _queries.GetByIdAsync(enrollmentId, cancellationToken);
}
