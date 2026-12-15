using OnlineLearningPlatform.Enrollment.Application.Commands;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Domain.Exceptions;
using EnrollmentAggregate = OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Application.Handlers.Commands;

internal sealed class CancelEnrollmentCommandHandler
{
    private readonly IEnrollmentRepository _repository;

    public CancelEnrollmentCommandHandler(IEnrollmentRepository repository)
    {
        _repository = repository;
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

        enrollment.Cancel(command.Reason);
        await _repository.UpdateAsync(enrollment, cancellationToken);
    }
}
