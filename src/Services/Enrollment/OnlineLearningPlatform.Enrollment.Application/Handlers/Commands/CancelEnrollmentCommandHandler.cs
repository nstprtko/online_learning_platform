using OnlineLearningPlatform.Enrollment.Application.Commands;
using OnlineLearningPlatform.Enrollment.Application.Events;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Domain.Exceptions;
using EnrollmentAggregate = OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Application.Handlers.Commands;

internal sealed class CancelEnrollmentCommandHandler
{
    private readonly IEnrollmentRepository _repository;
    private readonly IEnrollmentEventOutbox _eventOutbox;

    public CancelEnrollmentCommandHandler(
        IEnrollmentRepository repository,
        IEnrollmentEventOutbox eventOutbox)
    {
        _repository = repository;
        _eventOutbox = eventOutbox;
    }

    public async Task HandleAsync(
        CancelEnrollmentCommand command,
        CancellationToken cancellationToken = default)
    {
        EnrollmentAggregate enrollment =
            await _repository.GetTrackedByIdAsync(
                command.EnrollmentId,
                cancellationToken)
            ?? throw new EnrollmentNotFoundException(command.EnrollmentId);

        try
        {
            enrollment.Cancel(command.Reason);
        }
        catch (EnrollmentStateConflictException exception)
        {
            await _eventOutbox.RecordCancellationRejectedAsync(
                enrollment,
                exception.Code,
                command.Reason,
                cancellationToken);
            throw;
        }

        await _repository.UpdateAsync(enrollment, cancellationToken);
        await _eventOutbox.RecordEnrollmentCancelledAsync(
            enrollment, cancellationToken);
    }
}
