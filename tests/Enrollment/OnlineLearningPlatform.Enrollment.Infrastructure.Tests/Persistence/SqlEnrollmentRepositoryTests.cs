using Microsoft.EntityFrameworkCore;
using OnlineLearningPlatform.Enrollment.Application.Queries;
using OnlineLearningPlatform.Enrollment.Infrastructure.Persistence;
using OnlineLearningPlatform.Enrollment.Infrastructure.Repositories;
using EnrollmentAggregate =
    OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Tests.Persistence;

public sealed class SqlEnrollmentRepositoryTests
{
    [Fact]
    public async Task WritesTrackAggregatesAndQueriesProjectWithoutTracking()
    {
        var options = new DbContextOptionsBuilder<EnrollmentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var dbContext = new EnrollmentDbContext(options);
        var repository = new SqlEnrollmentRepository(dbContext);
        var enrollment = new EnrollmentAggregate(
            Guid.NewGuid(), Guid.NewGuid(), "web");

        await repository.AddAsync(enrollment);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var tracked = await repository.GetTrackedByIdAsync(enrollment.Id);
        Assert.NotNull(tracked);
        Assert.Same(tracked, dbContext.ChangeTracker
            .Entries<EnrollmentAggregate>().Single().Entity);

        tracked.Cancel("No longer available");
        await repository.UpdateAsync(tracked);
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var dto = await repository.GetByIdAsync(enrollment.Id);

        Assert.NotNull(dto);
        Assert.Equal("Cancelled", dto.Status);
        Assert.Equal("No longer available", dto.CancellationReason);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task ListUsesStableCursorAndReturnsNextCursorOnlyWhenAnotherPageExists()
    {
        var options = new DbContextOptionsBuilder<EnrollmentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var dbContext = new EnrollmentDbContext(options);
        var repository = new SqlEnrollmentRepository(dbContext);
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();
        var enrollments = Enumerable.Range(0, 3)
            .Select(_ => new EnrollmentAggregate(studentId, courseId))
            .ToArray();
        var ids = enrollments
            .Select(enrollment => enrollment.Id)
            .OrderBy(id => id)
            .ToArray();

        foreach (var enrollment in enrollments)
            await repository.AddAsync(enrollment);

        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        var firstPage = await repository.ListAsync(
            new EnrollmentQuery(null, null, null, 2, null));
        var secondPage = await repository.ListAsync(
            new EnrollmentQuery(null, null, null, 2, firstPage.NextCursor));

        Assert.Equal(ids[..2], firstPage.Items.Select(item => item.EnrollmentId));
        Assert.True(firstPage.HasNextPage);
        Assert.Equal(ids[1], firstPage.NextCursor);
        Assert.Equal(new[] { ids[2] }, secondPage.Items.Select(item => item.EnrollmentId));
        Assert.False(secondPage.HasNextPage);
        Assert.Null(secondPage.NextCursor);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }
}
