using OnlineLearningPlatform.Enrollment.Application.Contracts;
using OnlineLearningPlatform.Enrollment.Application.Handlers.Queries;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Queries;

namespace OnlineLearningPlatform.Enrollment.Application.Enrollments;

public sealed class GetEnrollmentService
{
    private readonly GetEnrollmentQueryHandler _handler;

    public GetEnrollmentService(IEnrollmentQueries queries)
    {
        _handler = new GetEnrollmentQueryHandler(queries);
    }

    public Task<EnrollmentDto?> ExecuteAsync(
        Guid enrollmentId,
        CancellationToken cancellationToken = default) =>
        _handler.HandleAsync(
            new GetEnrollmentQuery(enrollmentId),
            cancellationToken);
}
