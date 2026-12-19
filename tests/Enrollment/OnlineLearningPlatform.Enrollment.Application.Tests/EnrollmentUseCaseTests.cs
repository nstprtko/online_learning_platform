using OnlineLearningPlatform.Enrollment.Application.Contracts;
using OnlineLearningPlatform.Enrollment.Application.Enrollments;
using OnlineLearningPlatform.Enrollment.Application.Events;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Queries;
using OnlineLearningPlatform.Enrollment.Domain.Exceptions;
using EnrollmentAggregate =
    OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Application.Tests;

public sealed class EnrollmentUseCaseTests
{
    [Fact]
    public async Task Create_UsesDomainAggregateAndPersistsIt()
    {
        var repository = new EnrollmentStore();
        var service = new EnrollStudentService(repository, repository);
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();
        using var cancellation = new CancellationTokenSource();

        var result = await service.ExecuteAsync(
            studentId,
            courseId,
            "web",
            cancellation.Token);

        Assert.Equal(studentId, result.StudentId);
        Assert.Equal(courseId, result.CourseId);
        Assert.Equal("web", result.Source);
        Assert.True(result.IsActive);
        Assert.Same(result, repository.Find(result.Id));
        Assert.Equal(cancellation.Token, repository.LastWriteToken);
        Assert.Equal(["EnrollmentCreated"], repository.EventTypes);
    }

    [Fact]
    public async Task Create_PropagatesDomainInvariantExceptionWithoutPersisting()
    {
        var repository = new EnrollmentStore();
        var service = new EnrollStudentService(repository, repository);

        var exception = await Assert.ThrowsAsync<EnrollmentInvariantViolationException>(
            () => service.ExecuteAsync(Guid.Empty, Guid.NewGuid()));

        Assert.Equal(
            EnrollmentInvariantViolationException.ErrorCode,
            exception.Code);
        Assert.Empty(repository.Enrollments);
        Assert.Empty(repository.EventTypes);
    }

    [Fact]
    public async Task Cancel_UsesAggregateTransitionAndPropagatesStateConflict()
    {
        var enrollment = new EnrollmentAggregate(Guid.NewGuid(), Guid.NewGuid());
        var repository = new EnrollmentStore(enrollment);
        var service = new CancelEnrollmentService(repository, repository);

        await service.ExecuteAsync(enrollment.Id, "No longer available");

        Assert.False(enrollment.IsActive);
        Assert.False(enrollment.CanAccessCourse());
        Assert.Equal("No longer available", enrollment.CancellationReason);
        var priorReason = enrollment.CancellationReason;

        var exception = await Assert.ThrowsAsync<EnrollmentStateConflictException>(
            () => service.ExecuteAsync(enrollment.Id, "Changed reason"));

        Assert.Equal(EnrollmentStateConflictException.ErrorCode, exception.Code);
        Assert.False(enrollment.IsActive);
        Assert.Equal(priorReason, enrollment.CancellationReason);
        Assert.Equal(
            ["EnrollmentCancelled", "EnrollmentCancellationRejected"],
            repository.EventTypes);
    }

    [Fact]
    public async Task Cancel_MissingEnrollmentThrowsDomainNotFoundException()
    {
        var repository = new EnrollmentStore();
        var service = new CancelEnrollmentService(repository, repository);

        var exception = await Assert.ThrowsAsync<EnrollmentNotFoundException>(
            () => service.ExecuteAsync(Guid.NewGuid(), "Not needed"));

        Assert.Equal(EnrollmentNotFoundException.ErrorCode, exception.Code);
        Assert.Empty(repository.EventTypes);
    }

    [Fact]
    public async Task Queries_ReturnDtosAndPassFiltersAndCancellationToken()
    {
        var enrollment = new EnrollmentAggregate(Guid.NewGuid(), Guid.NewGuid());
        var repository = new EnrollmentStore(enrollment);
        var query = new EnrollmentQuery(
            enrollment.StudentId,
            enrollment.CourseId,
            "Active",
            10,
            null);
        using var cancellation = new CancellationTokenSource();

        var details = await new GetEnrollmentService(repository).ExecuteAsync(
            enrollment.Id,
            cancellation.Token);
        var page = await new ListEnrollmentsService(repository).ExecuteAsync(
            query,
            cancellation.Token);
        var hasAccess = await new CheckCourseAccessService(repository).ExecuteAsync(
            enrollment.StudentId,
            enrollment.CourseId,
            cancellation.Token);

        Assert.Equal(enrollment.Id, details!.EnrollmentId);
        Assert.Equal("Active", details.Status);
        Assert.Equal(query, repository.LastListQuery);
        Assert.Single(page.Items);
        Assert.Equal(enrollment.Id, page.Items[0].EnrollmentId);
        Assert.True(hasAccess);
        Assert.Equal(cancellation.Token, repository.LastQueryToken);
    }

    private sealed class EnrollmentStore :
        IEnrollmentRepository,
        IEnrollmentQueries,
        IEnrollmentEventOutbox
    {
        private readonly Dictionary<Guid, EnrollmentAggregate> _enrollments = [];

        public EnrollmentStore(params EnrollmentAggregate[] enrollments)
        {
            foreach (var enrollment in enrollments)
                _enrollments.Add(enrollment.Id, enrollment);
        }

        public IReadOnlyCollection<EnrollmentAggregate> Enrollments =>
            _enrollments.Values;

        public List<string> EventTypes { get; } = [];
        public CancellationToken LastWriteToken { get; private set; }
        public CancellationToken LastQueryToken { get; private set; }
        public EnrollmentQuery? LastListQuery { get; private set; }

        public EnrollmentAggregate? Find(Guid enrollmentId) =>
            _enrollments.GetValueOrDefault(enrollmentId);

        public Task AddAsync(
            EnrollmentAggregate enrollment,
            CancellationToken cancellationToken = default)
        {
            LastWriteToken = cancellationToken;
            _enrollments.Add(enrollment.Id, enrollment);
            return Task.CompletedTask;
        }

        public Task<EnrollmentAggregate?> GetTrackedByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            LastWriteToken = cancellationToken;
            return Task.FromResult(Find(id));
        }

        public Task UpdateAsync(
            EnrollmentAggregate enrollment,
            CancellationToken cancellationToken = default)
        {
            LastWriteToken = cancellationToken;
            _enrollments[enrollment.Id] = enrollment;
            return Task.CompletedTask;
        }

        public Task<EnrollmentDto?> GetByIdAsync(
            Guid enrollmentId,
            CancellationToken cancellationToken = default)
        {
            LastQueryToken = cancellationToken;
            return Task.FromResult(
                Find(enrollmentId) is { } enrollment ? ToDto(enrollment) : null);
        }

        public Task<EnrollmentPageDto> ListAsync(
            EnrollmentQuery query,
            CancellationToken cancellationToken = default)
        {
            LastQueryToken = cancellationToken;
            LastListQuery = query;
            var items = _enrollments.Values
                .Where(enrollment =>
                    (query.StudentId is null ||
                     enrollment.StudentId == query.StudentId) &&
                    (query.CourseId is null ||
                     enrollment.CourseId == query.CourseId) &&
                    (query.Status is null ||
                     (query.Status == "Active") == enrollment.IsActive))
                .Select(ToDto)
                .ToArray();

            return Task.FromResult(
                new EnrollmentPageDto(items, query.PageSize, false, null));
        }

        public Task<bool> HasAccessAsync(
            Guid studentId,
            Guid courseId,
            CancellationToken cancellationToken = default)
        {
            LastQueryToken = cancellationToken;
            return Task.FromResult(_enrollments.Values.Any(enrollment =>
                enrollment.StudentId == studentId &&
                enrollment.CourseId == courseId &&
                enrollment.CanAccessCourse()));
        }

        public Task RecordEnrollmentCreatedAsync(
            EnrollmentAggregate enrollment,
            CancellationToken cancellationToken = default)
        {
            EventTypes.Add("EnrollmentCreated");
            return Task.CompletedTask;
        }

        public Task RecordEnrollmentCancelledAsync(
            EnrollmentAggregate enrollment,
            CancellationToken cancellationToken = default)
        {
            EventTypes.Add("EnrollmentCancelled");
            return Task.CompletedTask;
        }

        public Task RecordCancellationRejectedAsync(
            EnrollmentAggregate enrollment,
            string rejectionCode,
            string attemptedReason,
            CancellationToken cancellationToken = default)
        {
            EventTypes.Add("EnrollmentCancellationRejected");
            return Task.CompletedTask;
        }

        private static EnrollmentDto ToDto(EnrollmentAggregate enrollment) =>
            new(
                enrollment.Id,
                enrollment.StudentId,
                enrollment.CourseId,
                enrollment.IsActive ? "Active" : "Cancelled",
                enrollment.CanAccessCourse(),
                enrollment.CancellationReason);
    }
}
