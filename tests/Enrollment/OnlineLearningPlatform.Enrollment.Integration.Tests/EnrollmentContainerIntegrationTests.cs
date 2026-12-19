using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace OnlineLearningPlatform.Enrollment.Integration.Tests;

[Collection(EnrollmentIntegrationCollection.Name)]
public sealed class EnrollmentContainerIntegrationTests
{
    private readonly EnrollmentIntegrationFactory _factory;

    public EnrollmentContainerIntegrationTests(
        EnrollmentIntegrationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreateAndGet_UseOpenApiContractAndPersistInSqlServer()
    {
        using var client = _factory.CreateClient();
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();
        var key = Guid.NewGuid();

        using var response = await CreateEnrollmentAsync(
            client,
            key,
            studentId,
            courseId,
            "web");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
        var body = document.RootElement;
        var enrollmentId = body.GetProperty("enrollmentId").GetGuid();
        Assert.Equal(studentId, body.GetProperty("studentId").GetGuid());
        Assert.Equal(courseId, body.GetProperty("courseId").GetGuid());
        Assert.Equal(JsonValueKind.String, body.GetProperty("status").ValueKind);
        Assert.Equal("Active", body.GetProperty("status").GetString());
        Assert.True(body.GetProperty("canAccessCourse").GetBoolean());

        using var get = await client.GetAsync(
            $"/api/v1/enrollments/{enrollmentId:D}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        using var getDocument = JsonDocument.Parse(
            await get.Content.ReadAsStringAsync());
        Assert.Equal(
            enrollmentId,
            getDocument.RootElement.GetProperty("enrollmentId").GetGuid());

        await using var connection = new Microsoft.Data.SqlClient.SqlConnection(
            _factory.SqlConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(*) FROM dbo.Enrollments WHERE Id = @enrollmentId";
        command.Parameters.AddWithValue("@enrollmentId", enrollmentId);
        Assert.Equal(1, Convert.ToInt32(await command.ExecuteScalarAsync()));

        command.Parameters.Clear();
        command.CommandText =
            """
            SELECT COUNT(*) FROM dbo.EnrollmentOutboxMessages
            WHERE EventType = 'EnrollmentCreated' AND PartitionKey = @enrollmentId
            """;
        command.Parameters.AddWithValue("@enrollmentId", enrollmentId);
        Assert.Equal(1, Convert.ToInt32(await command.ExecuteScalarAsync()));
    }

    [Fact]
    public async Task Create_ReplaysSameKeyAndRejectsChangedPayloadWithProblemDetails()
    {
        using var client = _factory.CreateClient();
        var key = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();

        using var first = await CreateEnrollmentAsync(
            client, key, studentId, courseId, "web");
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstBody = await first.Content.ReadAsStringAsync();

        using var replay = await CreateEnrollmentAsync(
            client, key, studentId, courseId, "web");
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal("true", replay.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(firstBody, await replay.Content.ReadAsStringAsync());

        using var mismatch = await CreateEnrollmentAsync(
            client, key, studentId, Guid.NewGuid(), "web");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, mismatch.StatusCode);
        Assert.Equal(
            "application/problem+json",
            mismatch.Content.Headers.ContentType!.MediaType);
        using var problem = JsonDocument.Parse(
            await mismatch.Content.ReadAsStringAsync());
        Assert.Equal(422, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(
            "idempotency.payload_mismatch",
            problem.RootElement.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(
            problem.RootElement.GetProperty("traceId").GetString()));

        await using var connection = new Microsoft.Data.SqlClient.SqlConnection(
            _factory.SqlConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(*) FROM dbo.EnrollmentOutboxMessages WHERE EventType = 'EnrollmentCreated'";
        Assert.Equal(1, Convert.ToInt32(await command.ExecuteScalarAsync()));
    }

    [Fact]
    public async Task CancelAndRejectDuplicateCancellation_WriteOutboxEventsOnce()
    {
        using var client = _factory.CreateClient();
        using var created = await CreateEnrollmentAsync(
            client,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "web");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var document = JsonDocument.Parse(
            await created.Content.ReadAsStringAsync());
        var enrollmentId = document.RootElement
            .GetProperty("enrollmentId")
            .GetGuid();

        var cancellationKey = Guid.NewGuid();
        using var cancelled = await CancelEnrollmentAsync(
            client, enrollmentId, cancellationKey, "No longer available");
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);

        using var cancellationReplay = await CancelEnrollmentAsync(
            client, enrollmentId, cancellationKey, "No longer available");
        Assert.Equal(HttpStatusCode.NoContent, cancellationReplay.StatusCode);
        Assert.Equal(
            "true",
            cancellationReplay.Headers.GetValues("Idempotent-Replayed").Single());

        using var rejected = await CancelEnrollmentAsync(
            client, enrollmentId, Guid.NewGuid(), "Duplicate cancellation");
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);

        await using var connection = new Microsoft.Data.SqlClient.SqlConnection(
            _factory.SqlConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT EventType FROM dbo.EnrollmentOutboxMessages
            WHERE PartitionKey = @enrollmentId
            ORDER BY EventType
            """;
        command.Parameters.AddWithValue("@enrollmentId", enrollmentId);
        await using var reader = await command.ExecuteReaderAsync();
        var eventTypes = new List<string>();
        while (await reader.ReadAsync())
            eventTypes.Add(reader.GetString(0));

        Assert.Equal(
            ["EnrollmentCancelled", "EnrollmentCancellationRejected",
             "EnrollmentCreated"],
            eventTypes);
    }

    [Fact]
    public async Task DistributedCache_RoundTripsUsingRealRedis()
    {
        using var scope = _factory.Services.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
        var key = $"integration:{Guid.NewGuid():N}";
        var value = Guid.NewGuid().ToString("D");

        await cache.SetStringAsync(key, value);

        Assert.Equal(value, await cache.GetStringAsync(key));
    }

    private static async Task<HttpResponseMessage> CreateEnrollmentAsync(
        HttpClient client,
        Guid idempotencyKey,
        Guid studentId,
        Guid courseId,
        string source)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/enrollments");
        request.Headers.Add(
            "Idempotency-Key",
            idempotencyKey.ToString("D"));
        request.Content = JsonContent.Create(new
        {
            studentId,
            courseId,
            source
        });
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> CancelEnrollmentAsync(
        HttpClient client,
        Guid enrollmentId,
        Guid idempotencyKey,
        string reason)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/enrollments/{enrollmentId:D}/cancellations");
        request.Headers.Add(
            "Idempotency-Key",
            idempotencyKey.ToString("D"));
        request.Content = JsonContent.Create(new { reason });
        return await client.SendAsync(request);
    }
}
