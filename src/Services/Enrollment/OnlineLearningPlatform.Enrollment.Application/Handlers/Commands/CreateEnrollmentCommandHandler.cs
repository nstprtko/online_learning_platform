using OnlineLearningPlatform.Enrollment.Application.Commands;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using EnrollmentAggregate = OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Application.Handlers.Commands;

internal sealed class CreateEnrollmentCommandHandler
{
    private readonly IEnrollmentRepository _repository;

    public CreateEnrollmentCommandHandler(IEnrollmentRepository repository)
    {
        _repository = repository;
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
        return enrollment;
    }
}
