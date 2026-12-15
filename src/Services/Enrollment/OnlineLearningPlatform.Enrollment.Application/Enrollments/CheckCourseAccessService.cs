using OnlineLearningPlatform.Enrollment.Application.Handlers.Queries;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Queries;

namespace OnlineLearningPlatform.Enrollment.Application.Enrollments;

public sealed class CheckCourseAccessService
{
    private readonly CheckCourseAccessQueryHandler _handler;

    public CheckCourseAccessService(IEnrollmentQueries queries)
    {
        _handler = new CheckCourseAccessQueryHandler(queries);
    }

    public Task<bool> ExecuteAsync(
        Guid studentId,
        Guid courseId,
        CancellationToken cancellationToken = default) =>
        _handler.HandleAsync(
            new CheckCourseAccessQuery(studentId, courseId),
            cancellationToken);
}