using OnlineLearningPlatform.Enrollment.Domain.Exceptions;

namespace OnlineLearningPlatform.Enrollment.Domain.Enrollments;

public sealed class Enrollment
{
    public Guid Id { get; private set; }
    public Guid StudentId { get; private set; }
    public Guid CourseId { get; private set; }
    public bool IsActive { get; private set; }
    public string? CancellationReason { get; private set; }
    public string? Source { get; private set; }

    public Enrollment(Guid studentId, Guid courseId, string? source = null)
    {
        if (studentId == Guid.Empty)
            throw new EnrollmentInvariantViolationException(
                "Student ID cannot be empty.");

        if (courseId == Guid.Empty)
            throw new EnrollmentInvariantViolationException(
                "Course ID cannot be empty.");

        Id = Guid.NewGuid();
        StudentId = studentId;
        CourseId = courseId;
        IsActive = true;
        Source = source;
    }

    public void Cancel()
    {
        if (!IsActive)
            throw new EnrollmentStateConflictException(
                "Enrollment is already cancelled.");

        IsActive = false;
        CancellationReason = null;
    }

    public void Cancel(string reason)
    {
        if (!IsActive)
            throw new EnrollmentStateConflictException(
                "Enrollment is already cancelled.");

        IsActive = false;
        CancellationReason = reason;
    }

    public bool CanAccessCourse() => IsActive;
}