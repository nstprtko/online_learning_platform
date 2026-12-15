using OnlineLearningPlatform.Enrollment.Application.Contracts;
using OnlineLearningPlatform.Enrollment.Application.Handlers.Queries;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Queries;

namespace OnlineLearningPlatform.Enrollment.Application.Enrollments;

public sealed class ListEnrollmentsService
{
    private readonly ListEnrollmentsQueryHandler _handler;

    public ListEnrollmentsService(IEnrollmentQueries queries)
    {
        _handler = new ListEnrollmentsQueryHandler(queries);
    }

    public Task<EnrollmentPageDto> ExecuteAsync(
        EnrollmentQuery query,
        CancellationToken cancellationToken = default) =>
        _handler.HandleAsync(query, cancellationToken);
}
