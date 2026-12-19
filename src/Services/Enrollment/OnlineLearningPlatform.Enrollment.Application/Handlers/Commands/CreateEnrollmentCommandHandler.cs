using OnlineLearningPlatform.Enrollment.Application.Commands;
using OnlineLearningPlatform.Enrollment.Application.Events;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using EnrollmentAggregate = OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Application.Handlers.Commands;

internal sealed class CreateEnrollmentCommandHandler
{
    private readonly IEnrollmentRepository _repository;
    private readonly IEnrollmentEventOutbox _eventOutbox;

    public CreateEnrollmentCommandHandler(
        IEnrollmentRepository repository,
        IEnrollmentEventOutbox eventOutbox)
    {
        _repository = repository;
        _eventOutbox = eventOutbox;
    }

    public async Task<EnrollmentAggregate> HandleAsync(
        CreateEnrollmentCommand command,
        CancellationToken cancellationToken = default)
    {
        var enrollment = new EnrollmentAggregate(
            command.StudentId,
            command.CourseId,
            command.Source);

        await _repository.AddAsync(enrollment, cancellationToken);
        await _eventOutbox.RecordEnrollmentCreatedAsync(
            enrollment, cancellationToken);
        return enrollment;
    }
}
