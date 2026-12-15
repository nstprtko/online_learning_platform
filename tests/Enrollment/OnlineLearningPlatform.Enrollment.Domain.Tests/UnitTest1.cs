using EnrollmentEntity = OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Domain.Tests;

public class EnrollmentTests
{
    [Fact]
    public void Constructor_CreatesActiveEnrollment()
    {
        var enrollment = new EnrollmentEntity(Guid.NewGuid(), Guid.NewGuid());

        Assert.True(enrollment.IsActive);
        Assert.True(enrollment.CanAccessCourse());
    }

    [Fact]
    public void Cancel_DisablesCourseAccess()
    {
        var enrollment = new EnrollmentEntity(Guid.NewGuid(), Guid.NewGuid());

        enrollment.Cancel();

        Assert.False(enrollment.IsActive);
        Assert.False(enrollment.CanAccessCourse());
    }

    [Fact]
    public void Cancel_WhenAlreadyCancelled_Throws()
    {
        var enrollment = new EnrollmentEntity(Guid.NewGuid(), Guid.NewGuid());
        enrollment.Cancel();

        var exception = Assert.Throws<OnlineLearningPlatform.Enrollment.Domain.Exceptions.EnrollmentStateConflictException>(
            () => enrollment.Cancel());

        Assert.Equal("enrollment.state_conflict", exception.Code);
        Assert.False(enrollment.IsActive);
    }

    [Fact]
    public void Constructor_RejectsEmptyStudentId()
    {
        var exception = Assert.Throws<OnlineLearningPlatform.Enrollment.Domain.Exceptions.EnrollmentInvariantViolationException>(
            () => new EnrollmentEntity(Guid.Empty, Guid.NewGuid()));

        Assert.Equal("enrollment.invariant_violation", exception.Code);
    }

    [Fact]
    public void Constructor_RejectsEmptyCourseId()
    {
        var exception = Assert.Throws<OnlineLearningPlatform.Enrollment.Domain.Exceptions.EnrollmentInvariantViolationException>(
            () => new EnrollmentEntity(Guid.NewGuid(), Guid.Empty));

        Assert.Equal("enrollment.invariant_violation", exception.Code);
    }

    [Fact]
    public void Cancel_StoresTheProvidedReason()
    {
        var enrollment = new EnrollmentEntity(Guid.NewGuid(), Guid.NewGuid());

        enrollment.Cancel("No longer available");

        Assert.False(enrollment.IsActive);
        Assert.Equal("No longer available", enrollment.CancellationReason);
    }

    [Fact]
    public void Cancel_WhenAlreadyCancelled_DoesNotChangeTheExistingReason()
    {
        var enrollment = new EnrollmentEntity(Guid.NewGuid(), Guid.NewGuid());
        enrollment.Cancel("First reason");

        var exception = Assert.Throws<OnlineLearningPlatform.Enrollment.Domain.Exceptions.EnrollmentStateConflictException>(
            () => enrollment.Cancel("Replacement reason"));

        Assert.Equal("enrollment.state_conflict", exception.Code);
        Assert.False(enrollment.IsActive);
        Assert.Equal("First reason", enrollment.CancellationReason);
    }
}
