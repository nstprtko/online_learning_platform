using OnlineLearningPlatform.Enrollment.Application.Contracts;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Queries;

namespace OnlineLearningPlatform.Enrollment.Application.Handlers.Queries;

internal sealed class GetEnrollmentQueryHandler
{
    private readonly IEnrollmentQueries _queries;

    public GetEnrollmentQueryHandler(IEnrollmentQueries queries)
    {
        _queries = queries;
    }

    public Task<EnrollmentDto?> HandleAsync(
        GetEnrollmentQuery query,
        CancellationToken cancellationToken = default) =>
        _queries.GetByIdAsync(query.EnrollmentId, cancellationToken);
}
