using OnlineLearningPlatform.Enrollment.Application.Commands;
using OnlineLearningPlatform.Enrollment.Application.Events;
using OnlineLearningPlatform.Enrollment.Application.Handlers.Commands;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using EnrollmentEntity = OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Application.Enrollments;

public sealed class EnrollStudentService
{
    private readonly CreateEnrollmentCommandHandler _handler;

    public EnrollStudentService(
        IEnrollmentRepository repository,
        IEnrollmentEventOutbox eventOutbox)
    {
        _handler = new CreateEnrollmentCommandHandler(repository, eventOutbox);
    }

    public Task<EnrollmentEntity> ExecuteAsync(
        Guid studentId,
        Guid courseId,
        string? source = null,
        CancellationToken cancellationToken = default) =>
        _handler.HandleAsync(
            new CreateEnrollmentCommand(studentId, courseId, source),
            cancellationToken);
}