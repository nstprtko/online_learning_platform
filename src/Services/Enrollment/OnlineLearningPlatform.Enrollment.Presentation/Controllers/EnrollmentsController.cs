using System.Text.Json;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using OnlineLearningPlatform.Enrollment.Application.Enrollments;
using OnlineLearningPlatform.Enrollment.Application.Idempotency;
using OnlineLearningPlatform.Enrollment.Application.Queries;
using OnlineLearningPlatform.Enrollment.Domain.Exceptions;
using OnlineLearningPlatform.Enrollment.Presentation.Contracts;

namespace OnlineLearningPlatform.Enrollment.Presentation.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class EnrollmentsController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly EnrollStudentService _enrollService;
    private readonly CancelEnrollmentService _cancelService;
    private readonly CheckCourseAccessService _accessService;
    private readonly GetEnrollmentService _getService;
    private readonly ListEnrollmentsService _listService;
    private readonly IIdempotencyExecutor _idempotencyExecutor;

    public EnrollmentsController(
        EnrollStudentService enrollService,
        CancelEnrollmentService cancelService,
        CheckCourseAccessService accessService,
        GetEnrollmentService getService,
        ListEnrollmentsService listService,
        IIdempotencyExecutor idempotencyExecutor)
    {
        _enrollService = enrollService;
        _cancelService = cancelService;
        _accessService = accessService;
        _getService = getService;
        _listService = listService;
        _idempotencyExecutor = idempotencyExecutor;
    }

    [HttpPost("enrollments")]
    public async Task<IActionResult> Enroll(
        [FromBody] CreateEnrollmentRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (idempotencyKey is null)
        {
            return Problem(
                StatusCodes.Status400BadRequest,
                "validation.contract_violation",
                "Idempotency-Key must be a UUID.",
                new Dictionary<string, string[]>
                {
                    ["Idempotency-Key"] = ["A UUID is required."]
                });
        }

        var canonicalRequest = JsonSerializer.Serialize(request, JsonOptions);
        var result = await _idempotencyExecutor.ExecuteAsync(
            "POST:/api/v1/enrollments",
            idempotencyKey.Value,
            canonicalRequest,
            async token =>
            {
                try
                {
                    var enrollment = await _enrollService.ExecuteAsync(
                        request.StudentId!.Value,
                        request.CourseId!.Value,
                        request.Source,
                        token);
                    var body = JsonSerializer.Serialize(
                        new Application.Contracts.EnrollmentDto(
                            enrollment.Id,
                            enrollment.StudentId,
                            enrollment.CourseId,
                            "Active",
                            enrollment.CanAccessCourse(),
                            enrollment.CancellationReason),
                        JsonOptions);
                    var location = $"/api/v1/enrollments/{enrollment.Id:D}";

                    return new IdempotencyResponse(
                        StatusCodes.Status201Created,
                        "application/json",
                        body,
                        new Dictionary<string, string>
                        {
                            ["Location"] = location
                        });
                }
                catch (EnrollmentInvariantViolationException exception)
                {
                    return ErrorSnapshot(
                        StatusCodes.Status422UnprocessableEntity,
                        exception.Code,
                        exception.Message);
                }
            },
            cancellationToken);

        return FromSnapshot(result);
    }

    [HttpGet("enrollments")]
    public async Task<IActionResult> List(
        [FromQuery] Guid? studentId,
        [FromQuery] Guid? courseId,
        [FromQuery] string? status,
        [FromQuery] int? pageSize,
        [FromQuery(Name = "after")] Guid? after,
        [FromQuery] string? sort,
        CancellationToken cancellationToken)
    {
        var requestedPageSize = pageSize ?? 20;
        if (requestedPageSize is < 1 or > 100)
        {
            return Problem(
                StatusCodes.Status400BadRequest,
                "validation.contract_violation",
                "pageSize must be between 1 and 100.");
        }

        if (status is not null and not ("Active" or "Cancelled"))
        {
            return Problem(
                StatusCodes.Status400BadRequest,
                "validation.contract_violation",
                "status must be Active or Cancelled.");
        }

        if (sort is not null and not "enrollmentId")
        {
            return Problem(
                StatusCodes.Status400BadRequest,
                "validation.contract_violation",
                "sort must be enrollmentId.");
        }

        var page = await _listService.ExecuteAsync(
            new EnrollmentQuery(
                studentId,
                courseId,
                status,
                requestedPageSize,
                after),
            cancellationToken);

        return Ok(page);
    }

    [HttpGet("enrollments/{enrollmentId}")]
    public async Task<IActionResult> Get(
        [FromRoute] Guid enrollmentId,
        CancellationToken cancellationToken)
    {
        var enrollment = await _getService.ExecuteAsync(
            enrollmentId, cancellationToken);

        return enrollment is null
            ? Problem(
                StatusCodes.Status404NotFound,
                "enrollment.not_found",
                $"Enrollment '{enrollmentId}' was not found.")
            : Ok(enrollment);
    }

    [HttpGet("students/{studentId}/enrollments")]
    public async Task<IActionResult> ListStudent(
        [FromRoute] Guid studentId,
        [FromQuery] Guid? courseId,
        [FromQuery] string? status,
        [FromQuery] int? pageSize,
        [FromQuery(Name = "after")] Guid? after,
        [FromQuery] string? sort,
        CancellationToken cancellationToken)
    {
        var requestedPageSize = pageSize ?? 20;
        if (!TryValidateListOptions(status, requestedPageSize, sort, out var error))
            return error!;

        var page = await _listService.ExecuteAsync(
            new EnrollmentQuery(
                studentId,
                courseId,
                status,
                requestedPageSize,
                after),
            cancellationToken);

        return Ok(page);
    }

    [HttpPost("enrollments/{enrollmentId}/cancellations")]
    public async Task<IActionResult> Cancel(
        [FromRoute] Guid enrollmentId,
        [FromBody] CancelEnrollmentRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (idempotencyKey is null)
        {
            return Problem(
                StatusCodes.Status400BadRequest,
                "validation.contract_violation",
                "Idempotency-Key must be a UUID.",
                new Dictionary<string, string[]>
                {
                    ["Idempotency-Key"] = ["A UUID is required."]
                });
        }

        var canonicalRequest = JsonSerializer.Serialize(request, JsonOptions);
        var operation = $"POST:/api/v1/enrollments/{enrollmentId:D}/cancellations";
        var result = await _idempotencyExecutor.ExecuteAsync(
            operation,
            idempotencyKey.Value,
            canonicalRequest,
            async token =>
            {
                try
                {
                    await _cancelService.ExecuteAsync(
                        enrollmentId, request.Reason, token);
                    return new IdempotencyResponse(
                        StatusCodes.Status204NoContent,
                        "application/json",
                        null,
                        new Dictionary<string, string>());
                }
                catch (EnrollmentNotFoundException exception)
                {
                    return ErrorSnapshot(
                        StatusCodes.Status404NotFound,
                        exception.Code,
                        exception.Message);
                }
                catch (EnrollmentStateConflictException exception)
                {
                    return ErrorSnapshot(
                        StatusCodes.Status409Conflict,
                        exception.Code,
                        exception.Message);
                }
                catch (EnrollmentInvariantViolationException exception)
                {
                    return ErrorSnapshot(
                        StatusCodes.Status422UnprocessableEntity,
                        exception.Code,
                        exception.Message);
                }
            },
            cancellationToken);

        return FromSnapshot(result);
    }

    [HttpGet("enrollments/access")]
    public async Task<IActionResult> CheckAccess(
        [FromQuery, Required] Guid? studentId,
        [FromQuery, Required] Guid? courseId,
        CancellationToken cancellationToken)
    {
        var hasAccess = await _accessService.ExecuteAsync(
            studentId!.Value, courseId!.Value, cancellationToken);

        return Ok(new CourseAccessDto(hasAccess));
    }

    private bool TryValidateListOptions(
        string? status,
        int pageSize,
        string? sort,
        out IActionResult? error)
    {
        error = null;
        if (pageSize is < 1 or > 100)
        {
            error = Problem(
                StatusCodes.Status400BadRequest,
                "validation.contract_violation",
                "pageSize must be between 1 and 100.");
            return false;
        }

        if (status is not null and not ("Active" or "Cancelled"))
        {
            error = Problem(
                StatusCodes.Status400BadRequest,
                "validation.contract_violation",
                "status must be Active or Cancelled.");
            return false;
        }

        if (sort is not null and not "enrollmentId")
        {
            error = Problem(
                StatusCodes.Status400BadRequest,
                "validation.contract_violation",
                "sort must be enrollmentId.");
            return false;
        }

        return true;
    }

    private IActionResult FromSnapshot(IdempotencyExecutionResult result)
    {
        Response.Headers["Idempotent-Replayed"] =
            result.Replayed ? "true" : "false";

        foreach (var header in result.Response.Headers)
            Response.Headers[header.Key] = header.Value;

        if (result.Response.Body is null)
            return StatusCode(result.Response.StatusCode);

        return new ContentResult
        {
            StatusCode = result.Response.StatusCode,
            ContentType = result.Response.ContentType,
            Content = result.Response.Body
        };
    }

    private IdempotencyResponse ErrorSnapshot(
        int statusCode,
        string errorCode,
        string detail) =>
        new(
            statusCode,
            "application/problem+json",
            JsonSerializer.Serialize(
                CreateProblemDetails(statusCode, errorCode, detail),
                JsonOptions),
            new Dictionary<string, string>());

    private ObjectResult Problem(
        int statusCode,
        string errorCode,
        string detail,
        IDictionary<string, string[]>? errors = null)
    {
        var result = new ObjectResult(
            CreateProblemDetails(statusCode, errorCode, detail, errors))
        {
            StatusCode = statusCode
        };
        result.ContentTypes.Add("application/problem+json");
        return result;
    }

    private ProblemDetailsResponse CreateProblemDetails(
        int statusCode,
        string errorCode,
        string detail,
        IDictionary<string, string[]>? errors = null) =>
        new(
            $"https://onlinelab.local/errors/{errorCode}",
            statusCode switch
            {
                StatusCodes.Status400BadRequest => "Input contract validation error",
                StatusCodes.Status404NotFound => "Enrollment not found",
                StatusCodes.Status409Conflict => "Enrollment state conflict",
                StatusCodes.Status422UnprocessableEntity => "Enrollment invariant violation",
                _ => "Enrollment request failed"
            },
            statusCode,
            detail,
            HttpContext.Request.Path,
            errorCode,
            System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier,
            errors);
}
