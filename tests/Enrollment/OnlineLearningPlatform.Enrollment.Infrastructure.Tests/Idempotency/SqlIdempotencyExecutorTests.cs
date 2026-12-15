using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OnlineLearningPlatform.Enrollment.Application.Idempotency;
using OnlineLearningPlatform.Enrollment.Infrastructure.Idempotency;
using OnlineLearningPlatform.Enrollment.Infrastructure.Persistence;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Tests.Idempotency;

public sealed class SqlIdempotencyExecutorTests
{
    [Fact]
    public async Task ConcurrentMatchingRequestGetsInProgressAndCompletedRequestReplays()
    {
        var root = new InMemoryDatabaseRoot();
        var databaseName = Guid.NewGuid().ToString("N");
        var firstOptions = new DbContextOptionsBuilder<EnrollmentDbContext>()
            .UseInMemoryDatabase(databaseName, root)
            .Options;
        var secondOptions = new DbContextOptionsBuilder<EnrollmentDbContext>()
            .UseInMemoryDatabase(databaseName, root)
            .Options;
        await using var firstContext = new EnrollmentDbContext(firstOptions);
        await using var secondContext = new EnrollmentDbContext(secondOptions);
        var firstExecutor = new SqlIdempotencyExecutor(firstContext);
        var secondExecutor = new SqlIdempotencyExecutor(secondContext);
        var key = Guid.NewGuid();
        var started = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var originalResponse = new IdempotencyResponse(
            201,
            "application/json",
            "{\"enrollmentId\":\"00000000-0000-0000-0000-000000000001\"}",
            new Dictionary<string, string>
            {
                ["Location"] = "/api/v1/enrollments/00000000-0000-0000-0000-000000000001"
            });

        var firstTask = firstExecutor.ExecuteAsync(
            "POST:/api/v1/enrollments",
            key,
            "{\"studentId\":\"student\",\"courseId\":\"course\"}",
            async _ =>
            {
                started.SetResult();
                await release.Task;
                return originalResponse;
            });

        await started.Task;
        var inProgress = await Assert.ThrowsAsync<IdempotencyInProgressException>(
            () => secondExecutor.ExecuteAsync(
                "POST:/api/v1/enrollments",
                key,
                "{\"studentId\":\"student\",\"courseId\":\"course\"}",
                _ => throw new InvalidOperationException(
                    "The in-progress request must not execute twice.")));
        Assert.Equal("idempotency.in_progress", inProgress.Code);
        Assert.Equal(1, inProgress.RetryAfterSeconds);

        release.SetResult();
        var firstResult = await firstTask;
        Assert.False(firstResult.Replayed);
        Assert.Equal(originalResponse, firstResult.Response);

        await using var replayContext = new EnrollmentDbContext(secondOptions);
        var replayExecutor = new SqlIdempotencyExecutor(replayContext);
        var replay = await replayExecutor.ExecuteAsync(
            "POST:/api/v1/enrollments",
            key,
            "{\"studentId\":\"student\",\"courseId\":\"course\"}",
            _ => throw new InvalidOperationException(
                "A completed replay must not execute domain logic."));

        Assert.True(replay.Replayed);
        Assert.Equal(originalResponse.StatusCode, replay.Response.StatusCode);
        Assert.Equal(originalResponse.ContentType, replay.Response.ContentType);
        Assert.Equal(originalResponse.Body, replay.Response.Body);
        Assert.Equal(
            originalResponse.Headers["Location"],
            replay.Response.Headers["Location"]);
    }
}
