using OnlineLearningPlatform.Enrollment.Application.Interfaces;

namespace OnlineLearningPlatform.Enrollment.Application.Enrollments;

public sealed class CheckCourseAccessService
{
    private readonly IEnrollmentQueries _queries;

    public CheckCourseAccessService(IEnrollmentQueries queries)
    {
        _queries = queries;
    }

    public async Task<bool> ExecuteAsync(
        Guid studentId,
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        return await _queries.HasAccessAsync(
            studentId, courseId, cancellationToken);
    }
}