using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Queries;

namespace OnlineLearningPlatform.Enrollment.Application.Handlers.Queries;

internal sealed class CheckCourseAccessQueryHandler
{
    private readonly IEnrollmentQueries _queries;

    public CheckCourseAccessQueryHandler(IEnrollmentQueries queries)
    {
        _queries = queries;
    }

    public Task<bool> HandleAsync(
        CheckCourseAccessQuery query,
        CancellationToken cancellationToken = default) =>
        _queries.HasAccessAsync(
            query.StudentId,
            query.CourseId,
            cancellationToken);
}
