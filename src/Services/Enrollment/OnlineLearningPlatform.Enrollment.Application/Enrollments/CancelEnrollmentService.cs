using OnlineLearningPlatform.Enrollment.Application.Commands;
using OnlineLearningPlatform.Enrollment.Application.Events;
using OnlineLearningPlatform.Enrollment.Application.Handlers.Commands;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;

namespace OnlineLearningPlatform.Enrollment.Application.Enrollments;

public sealed class CancelEnrollmentService
{
    private readonly CancelEnrollmentCommandHandler _handler;

    public CancelEnrollmentService(
        IEnrollmentRepository repository,
        IEnrollmentEventOutbox eventOutbox)
    {
        _handler = new CancelEnrollmentCommandHandler(repository, eventOutbox);
    }

    public Task ExecuteAsync(
        Guid enrollmentId,
        string reason,
        CancellationToken cancellationToken = default) =>
        _handler.HandleAsync(
            new CancelEnrollmentCommand(enrollmentId, reason),
            cancellationToken);
}