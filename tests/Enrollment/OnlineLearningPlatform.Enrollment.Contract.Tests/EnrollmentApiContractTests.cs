using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using YamlDotNet.RepresentationModel;

namespace OnlineLearningPlatform.Enrollment.Contract.Tests;

public sealed class EnrollmentApiContractTests
{
    [Fact]
    public async Task ScalarUi_IsAvailableInDevelopment()
    {
        await using var factory = new EnrollmentApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/scalar/v1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "text/html",
            response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public void ContractDocument_DeclaresTheImplementedRoutesAndConstraints()
    {
        var root = FindRepositoryRoot();
        using var reader = File.OpenText(
            Path.Combine(root, "docs", "contracts", "openapi-enrollment.yaml"));
        var yaml = new YamlStream();
        yaml.Load(reader);
        var rootNode = AsMap(yaml.Documents[0].RootNode);
        Assert.Equal("3.1.0", AsScalar(rootNode["openapi"]));
        var paths = AsMap(rootNode["paths"]);

        Assert.Contains("/api/v1/enrollments", ScalarKeys(paths));
        Assert.Contains("/api/v1/enrollments/{enrollmentId}", ScalarKeys(paths));
        Assert.Contains(
            "/api/v1/students/{studentId}/enrollments",
            ScalarKeys(paths));
        Assert.Contains(
            "/api/v1/enrollments/{enrollmentId}/cancellations",
            ScalarKeys(paths));
        Assert.Contains("/api/v1/enrollments/access", ScalarKeys(paths));

        var components = AsMap(rootNode["components"]);
        var idempotencyKey = AsMap(
            AsMap(components["parameters"])["IdempotencyKeyHeader"]);
        Assert.Equal("Idempotency-Key", AsScalar(idempotencyKey["name"]));
        Assert.Equal("header", AsScalar(idempotencyKey["in"]));
        Assert.Equal("true", AsScalar(idempotencyKey["required"]));
        Assert.Equal(
            "uuid",
            AsScalar(AsMap(idempotencyKey["schema"])["format"]));

        foreach (var path in paths.Children)
        {
            foreach (var method in AsMap(path.Value).Children
                         .Where(item => AsScalar(item.Key) == "post"))
            {
                var operation = AsMap(method.Value);
                Assert.Equal(
                    "true",
                    AsScalar(AsMap(operation["requestBody"])["required"]));
                Assert.Contains(
                    AsSequence(operation["parameters"]).Children,
                    parameter =>
                        AsScalar(AsMap(parameter)["$ref"]) ==
                        "#/components/parameters/IdempotencyKeyHeader");
            }
        }

        var createPath = AsMap(paths["/api/v1/enrollments"]);
        var createOperation = AsMap(createPath["post"]);
        var createResponses = AsMap(createOperation["responses"]);
        Assert.Contains("201", ScalarKeys(createResponses));
        Assert.Contains("400", ScalarKeys(createResponses));
        Assert.Contains("409", ScalarKeys(createResponses));

        var problemDetails = AsMap(
            AsMap(components["schemas"])["ProblemDetails"]);
        Assert.Equal("false", AsScalar(problemDetails["additionalProperties"]));
        var problemRequired = ScalarValues(
            AsSequence(problemDetails["required"])).ToArray();
        Assert.Contains("errorCode", problemRequired);
        Assert.Contains("traceId", problemRequired);

        foreach (var response in AsMap(components["responses"]).Children)
        {
            var content = AsMap(AsMap(response.Value)["content"]);
            Assert.Contains("application/problem+json", ScalarKeys(content));
            Assert.Equal(
                "#/components/schemas/ProblemDetails",
                AsScalar(
                    AsMap(
                        AsMap(content["application/problem+json"])["schema"])["$ref"]));
        }

        var schemas = AsMap(components["schemas"]);
        var request = AsMap(schemas["CreateEnrollmentRequest"]);
        Assert.Equal("false", AsScalar(request["additionalProperties"]));
        Assert.Contains("studentId", ScalarValues(AsSequence(request["required"])));
        Assert.Contains("courseId", ScalarValues(AsSequence(request["required"])));
        Assert.Equal(
            "20",
            AsScalar(AsMap(AsMap(request["properties"])["source"])["maxLength"]));
        Assert.Equal(
            new[] { "string", "null" },
            ScalarValues(
                AsSequence(AsMap(AsMap(request["properties"])["source"])["type"]))
                .ToArray());
        Assert.Equal(
            new[] { "web", "mobile", "partner", "null" },
            ScalarValues(
                AsSequence(AsMap(AsMap(request["properties"])["source"])["enum"]))
                .ToArray());

        var cancellation = AsMap(schemas["CancelEnrollmentRequest"]);
        Assert.Equal("false", AsScalar(cancellation["additionalProperties"]));
        Assert.Contains("reason", ScalarValues(AsSequence(cancellation["required"])));
        var reason = AsMap(AsMap(cancellation["properties"])["reason"]);
        Assert.Equal("3", AsScalar(reason["minLength"]));
        Assert.Equal("250", AsScalar(reason["maxLength"]));
        Assert.False(string.IsNullOrWhiteSpace(AsScalar(reason["pattern"])));

        var enrollment = AsMap(schemas["EnrollmentDto"]);
        var enrollmentProperties = AsMap(enrollment["properties"]);
        var enrollmentRequired =
            ScalarValues(AsSequence(enrollment["required"])).ToArray();
        Assert.Contains("enrollmentId", enrollmentRequired);
        Assert.Contains("studentId", enrollmentRequired);
        Assert.Contains("courseId", enrollmentRequired);
        Assert.Contains("status", enrollmentRequired);
        Assert.Contains("canAccessCourse", enrollmentRequired);
        Assert.Equal("uuid", AsScalar(AsMap(enrollmentProperties["enrollmentId"])["format"]));
        Assert.Equal("uuid", AsScalar(AsMap(enrollmentProperties["studentId"])["format"]));
        Assert.Equal("uuid", AsScalar(AsMap(enrollmentProperties["courseId"])["format"]));

        var status = AsMap(schemas["EnrollmentStatus"]);
        Assert.Equal(
            new[] { "Active", "Cancelled" },
            ScalarValues(AsSequence(status["enum"])).ToArray());
        var access = AsMap(schemas["CourseAccessDto"]);
        Assert.Equal(
            "boolean",
            AsScalar(
                AsMap(AsMap(access["properties"])["hasAccess"])["type"]));
    }

    [Fact]
    public async Task CreateReplayAndReads_MatchTheContractAndAvoidDuplicates()
    {
        await using var factory = new EnrollmentApiFactory();
        using var client = factory.CreateClient();
        var studentId = Guid.NewGuid();
        var courseId = Guid.NewGuid();
        var idempotencyKey = Guid.NewGuid();
        var payload = new
        {
            studentId,
            courseId,
            source = "web"
        };

        using var first = await SendCreateAsync(
            client, idempotencyKey, payload);
        Assert.True(
            first.StatusCode == HttpStatusCode.Created,
            $"Expected 201, got {(int)first.StatusCode}: " +
            await first.Content.ReadAsStringAsync());
        Assert.Equal("false", first.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.NotNull(first.Headers.Location);
        var firstBody = await first.Content.ReadAsStringAsync();
        using var firstJson = JsonDocument.Parse(firstBody);
        var enrollment = firstJson.RootElement;
        var enrollmentId = enrollment.GetProperty("enrollmentId").GetGuid();
        Assert.Equal(studentId, enrollment.GetProperty("studentId").GetGuid());
        Assert.Equal(courseId, enrollment.GetProperty("courseId").GetGuid());
        Assert.Equal("Active", enrollment.GetProperty("status").GetString());
        Assert.True(enrollment.GetProperty("canAccessCourse").GetBoolean());
        Assert.Equal(
            $"/api/v1/enrollments/{enrollmentId:D}",
            first.Headers.Location!.OriginalString);

        using var replay = await SendCreateAsync(
            client, idempotencyKey, payload);
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal("true", replay.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(firstBody, await replay.Content.ReadAsStringAsync());
        Assert.Equal(first.Headers.Location, replay.Headers.Location);

        using var get = await client.GetAsync(
            $"/api/v1/enrollments/{enrollmentId:D}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        using var getJson = JsonDocument.Parse(
            await get.Content.ReadAsStringAsync());
        Assert.Equal(enrollmentId, getJson.RootElement.GetProperty("enrollmentId").GetGuid());

        using var access = await client.GetAsync(
            $"/api/v1/enrollments/access?studentId={studentId:D}&courseId={courseId:D}");
        Assert.Equal(HttpStatusCode.OK, access.StatusCode);
        using var accessJson = JsonDocument.Parse(
            await access.Content.ReadAsStringAsync());
        Assert.True(accessJson.RootElement.GetProperty("hasAccess").GetBoolean());

        using var list = await client.GetAsync(
            $"/api/v1/enrollments?studentId={studentId:D}&pageSize=1");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var listJson = JsonDocument.Parse(
            await list.Content.ReadAsStringAsync());
        Assert.Single(listJson.RootElement.GetProperty("items").EnumerateArray());
        Assert.False(listJson.RootElement.GetProperty("hasNextPage").GetBoolean());
        using var studentList = await client.GetAsync(
            $"/api/v1/students/{studentId:D}/enrollments?courseId={courseId:D}");
        Assert.Equal(HttpStatusCode.OK, studentList.StatusCode);
        using var studentListJson = JsonDocument.Parse(
            await studentList.Content.ReadAsStringAsync());
        Assert.Single(
            studentListJson.RootElement.GetProperty("items").EnumerateArray());

        var elapsed = new List<double>();
        var serverErrors = 0;
        for (var index = 0; index < 20; index++)
        {
            var timer = Stopwatch.StartNew();
            using var repeated = await SendCreateAsync(
                client, idempotencyKey, payload);
            timer.Stop();
            elapsed.Add(timer.Elapsed.TotalMilliseconds);
            if ((int)repeated.StatusCode >= 500)
                serverErrors++;
            Assert.Equal(HttpStatusCode.Created, repeated.StatusCode);
        }

        elapsed.Sort();
        var p95 = elapsed[(int)Math.Ceiling(elapsed.Count * 0.95) - 1];
        Assert.True(p95 < 400, $"Local repeated-call p95 was {p95:F2} ms.");
        Assert.Equal(0, serverErrors);

        using var afterRetries = await client.GetAsync(
            $"/api/v1/enrollments?studentId={studentId:D}&pageSize=100");
        using var afterRetriesJson = JsonDocument.Parse(
            await afterRetries.Content.ReadAsStringAsync());
        Assert.Single(
            afterRetriesJson.RootElement.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task ReusingKeyWithDifferentPayload_IsRejectedAndDoesNotCreateAnotherEnrollment()
    {
        await using var factory = new EnrollmentApiFactory();
        using var client = factory.CreateClient();
        var key = Guid.NewGuid();

        using var first = await SendCreateAsync(
            client,
            key,
            new { studentId = Guid.NewGuid(), courseId = Guid.NewGuid() });
        Assert.True(
            first.StatusCode == HttpStatusCode.Created,
            $"Expected 201, got {(int)first.StatusCode}: " +
            await first.Content.ReadAsStringAsync());

        using var mismatch = await SendCreateAsync(
            client,
            key,
            new { studentId = Guid.NewGuid(), courseId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, mismatch.StatusCode);
        Assert.Equal(
            "application/problem+json",
            mismatch.Content.Headers.ContentType!.MediaType);
        using var problem = JsonDocument.Parse(
            await mismatch.Content.ReadAsStringAsync());
        Assert.Equal(
            "idempotency.payload_mismatch",
            problem.RootElement.GetProperty("errorCode").GetString());
        AssertProblemDetailsShape(problem.RootElement, 422);

        using var list = await client.GetAsync(
            "/api/v1/enrollments?pageSize=100");
        using var listJson = JsonDocument.Parse(
            await list.Content.ReadAsStringAsync());
        Assert.Single(listJson.RootElement.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task ListEndpoint_AdvancesCursorWithoutRepeatingEnrollments()
    {
        await using var factory = new EnrollmentApiFactory();
        using var client = factory.CreateClient();
        var studentId = Guid.NewGuid();

        for (var index = 0; index < 2; index++)
        {
            using var created = await SendCreateAsync(
                client,
                Guid.NewGuid(),
                new
                {
                    studentId,
                    courseId = Guid.NewGuid()
                });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        using var firstPage = await client.GetAsync(
            "/api/v1/enrollments?pageSize=1&sort=enrollmentId");
        Assert.Equal(HttpStatusCode.OK, firstPage.StatusCode);
        using var firstPageJson = JsonDocument.Parse(
            await firstPage.Content.ReadAsStringAsync());
        var firstPageRoot = firstPageJson.RootElement;
        Assert.True(firstPageRoot.GetProperty("hasNextPage").GetBoolean());
        Assert.Single(firstPageRoot.GetProperty("items").EnumerateArray());
        var cursor = firstPageRoot.GetProperty("nextCursor").GetGuid();

        using var secondPage = await client.GetAsync(
            $"/api/v1/enrollments?pageSize=1&after={cursor:D}&sort=enrollmentId");
        Assert.Equal(HttpStatusCode.OK, secondPage.StatusCode);
        using var secondPageJson = JsonDocument.Parse(
            await secondPage.Content.ReadAsStringAsync());
        var secondPageRoot = secondPageJson.RootElement;
        Assert.False(secondPageRoot.GetProperty("hasNextPage").GetBoolean());
        var secondItems = secondPageRoot.GetProperty("items")
            .EnumerateArray()
            .ToArray();
        Assert.Single(secondItems);
        Assert.NotEqual(
            firstPageRoot.GetProperty("items")[0]
                .GetProperty("enrollmentId").GetGuid(),
            secondItems[0].GetProperty("enrollmentId").GetGuid());
    }

    [Fact]
    public async Task Cancellation_UsesIdempotentIntentAndReturnsStateConflictForNewIntent()
    {
        await using var factory = new EnrollmentApiFactory();
        using var client = factory.CreateClient();
        using var created = await SendCreateAsync(
            client,
            Guid.NewGuid(),
            new { studentId = Guid.NewGuid(), courseId = Guid.NewGuid() });
        Assert.True(
            created.StatusCode == HttpStatusCode.Created,
            $"Expected 201, got {(int)created.StatusCode}: " +
            await created.Content.ReadAsStringAsync());
        using var createdJson = JsonDocument.Parse(
            await created.Content.ReadAsStringAsync());
        var enrollmentId =
            createdJson.RootElement.GetProperty("enrollmentId").GetGuid();
        var cancellationKey = Guid.NewGuid();

        using var cancelled = await SendCancelAsync(
            client, enrollmentId, cancellationKey);
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.Null(cancelled.Content.Headers.ContentType);
        using var cancellationReplay = await SendCancelAsync(
            client, enrollmentId, cancellationKey);
        Assert.Equal(HttpStatusCode.NoContent, cancellationReplay.StatusCode);
        Assert.Equal(
            "true",
            cancellationReplay.Headers.GetValues("Idempotent-Replayed").Single());

        using var conflict = await SendCancelAsync(
            client, enrollmentId, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using var problem = JsonDocument.Parse(
            await conflict.Content.ReadAsStringAsync());
        Assert.Equal(
            "enrollment.state_conflict",
            problem.RootElement.GetProperty("errorCode").GetString());
        AssertProblemDetailsShape(problem.RootElement, 409);

        using var get = await client.GetAsync(
            $"/api/v1/enrollments/{enrollmentId:D}");
        using var getJson = JsonDocument.Parse(
            await get.Content.ReadAsStringAsync());
        Assert.Equal("Cancelled", getJson.RootElement.GetProperty("status").GetString());
        Assert.Equal(
            "No longer available",
            getJson.RootElement.GetProperty("cancellationReason").GetString());
    }

    [Fact]
    public async Task InvalidRequests_ReturnContractProblemDetails()
    {
        await using var factory = new EnrollmentApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post, "/api/v1/enrollments");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("D"));
        request.Content = JsonContent.Create(new
        {
            studentId = Guid.NewGuid(),
            courseId = Guid.NewGuid(),
            unexpected = true
        });

        using var invalid = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(
            "application/problem+json",
            invalid.Content.Headers.ContentType!.MediaType);
        using var problem = JsonDocument.Parse(
            await invalid.Content.ReadAsStringAsync());
        Assert.Equal(
            "validation.contract_violation",
            problem.RootElement.GetProperty("errorCode").GetString());
        AssertProblemDetailsShape(problem.RootElement, 400);

        using var invalidPage = await client.GetAsync(
            "/api/v1/enrollments?pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);

        using var missingAccessParameter = await client.GetAsync(
            $"/api/v1/enrollments/access?studentId={Guid.NewGuid():D}");
        Assert.Equal(
            HttpStatusCode.BadRequest,
            missingAccessParameter.StatusCode);

        using var zeroUuidKey = await SendCreateAsync(
            client,
            Guid.Empty,
            new { studentId = Guid.NewGuid(), courseId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Created, zeroUuidKey.StatusCode);

        using var invalidSource = await SendCreateAsync(
            client,
            Guid.NewGuid(),
            new
            {
                studentId = Guid.NewGuid(),
                courseId = Guid.NewGuid(),
                source = "unsupported"
            });
        Assert.Equal(HttpStatusCode.BadRequest, invalidSource.StatusCode);

        using var missingEnrollment = await client.GetAsync(
            $"/api/v1/enrollments/{Guid.NewGuid():D}");
        Assert.Equal(HttpStatusCode.NotFound, missingEnrollment.StatusCode);
        Assert.Equal(
            "application/problem+json",
            missingEnrollment.Content.Headers.ContentType!.MediaType);
        using var missingEnrollmentProblem = JsonDocument.Parse(
            await missingEnrollment.Content.ReadAsStringAsync());
        Assert.Equal(
            "enrollment.not_found",
            missingEnrollmentProblem.RootElement.GetProperty("errorCode").GetString());
        AssertProblemDetailsShape(missingEnrollmentProblem.RootElement, 404);
    }

    private static async Task<HttpResponseMessage> SendCreateAsync(
        HttpClient client,
        Guid key,
        object body)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post, "/api/v1/enrollments");
        request.Headers.Add("Idempotency-Key", key.ToString("D"));
        request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> SendCancelAsync(
        HttpClient client,
        Guid enrollmentId,
        Guid key)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/enrollments/{enrollmentId:D}/cancellations");
        request.Headers.Add("Idempotency-Key", key.ToString("D"));
        request.Content = JsonContent.Create(
            new { reason = "No longer available" });
        return await client.SendAsync(request);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName, "OnlineLearningPlatform.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ??
            throw new DirectoryNotFoundException(
                "Could not locate OnlineLearningPlatform.slnx.");
    }

    private static void AssertProblemDetailsShape(
        JsonElement problem,
        int expectedStatus)
    {
        Assert.Equal(expectedStatus, problem.GetProperty("status").GetInt32());
        Assert.True(Uri.TryCreate(
            problem.GetProperty("type").GetString(),
            UriKind.Absolute,
            out _));
        Assert.False(string.IsNullOrWhiteSpace(
            problem.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(
            problem.GetProperty("detail").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(
            problem.GetProperty("instance").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(
            problem.GetProperty("errorCode").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(
            problem.GetProperty("traceId").GetString()));
    }

    private static YamlMappingNode AsMap(YamlNode node) =>
        Assert.IsType<YamlMappingNode>(node);

    private static YamlSequenceNode AsSequence(YamlNode node) =>
        Assert.IsType<YamlSequenceNode>(node);

    private static string AsScalar(YamlNode node) =>
        Assert.IsType<YamlScalarNode>(node).Value!;

    private static IEnumerable<string> ScalarKeys(YamlMappingNode mapping) =>
        mapping.Children.Keys.Select(AsScalar);

    private static IEnumerable<string> ScalarValues(YamlSequenceNode sequence) =>
        sequence.Children.Select(AsScalar);

    private sealed class EnrollmentApiFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration(configuration =>
            {
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Kafka:Enabled"] = "false",
                        ["Persistence:DatabaseName"] =
                            Guid.NewGuid().ToString("N")
                    });
            });
        }
    }
}
