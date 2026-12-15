using OnlineLearningPlatform.Enrollment.Application.Contracts;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Queries;

namespace OnlineLearningPlatform.Enrollment.Application.Handlers.Queries;

internal sealed class ListEnrollmentsQueryHandler
{
    private readonly IEnrollmentQueries _queries;

    public ListEnrollmentsQueryHandler(IEnrollmentQueries queries)
    {
        _queries = queries;
    }

    public Task<EnrollmentPageDto> HandleAsync(
        EnrollmentQuery query,
        CancellationToken cancellationToken = default) =>
        _queries.ListAsync(query, cancellationToken);
}
