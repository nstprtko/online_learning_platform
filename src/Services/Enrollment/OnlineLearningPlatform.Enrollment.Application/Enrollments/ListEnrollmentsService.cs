using OnlineLearningPlatform.Enrollment.Application.Contracts;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Queries;

namespace OnlineLearningPlatform.Enrollment.Application.Enrollments;

public sealed class ListEnrollmentsService
{
    private readonly IEnrollmentQueries _queries;

    public ListEnrollmentsService(IEnrollmentQueries queries)
    {
        _queries = queries;
    }

    public Task<EnrollmentPageDto> ExecuteAsync(
        EnrollmentQuery query,
        CancellationToken cancellationToken = default) =>
        _queries.ListAsync(query, cancellationToken);
}
