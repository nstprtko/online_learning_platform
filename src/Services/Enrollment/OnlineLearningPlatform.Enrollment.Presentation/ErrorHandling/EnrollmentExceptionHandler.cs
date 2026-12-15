using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using OnlineLearningPlatform.Enrollment.Application.Idempotency;
using OnlineLearningPlatform.Enrollment.Domain.Exceptions;
using OnlineLearningPlatform.Enrollment.Presentation.Contracts;

namespace OnlineLearningPlatform.Enrollment.Presentation.ErrorHandling;

internal sealed class EnrollmentExceptionHandler : IExceptionHandler
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            IdempotencyInProgressException inProgress =>
                Create(
                    httpContext,
                    StatusCodes.Status409Conflict,
                    inProgress.Code,
                    inProgress.Message),
            IdempotencyPayloadMismatchException mismatch =>
                Create(
                    httpContext,
                    StatusCodes.Status422UnprocessableEntity,
                    mismatch.Code,
                    mismatch.Message),
            EnrollmentNotFoundException notFound =>
                Create(
                    httpContext,
                    StatusCodes.Status404NotFound,
                    notFound.Code,
                    notFound.Message),
            EnrollmentStateConflictException conflict =>
                Create(
                    httpContext,
                    StatusCodes.Status409Conflict,
                    conflict.Code,
                    conflict.Message),
            EnrollmentInvariantViolationException invariant =>
                Create(
                    httpContext,
                    StatusCodes.Status422UnprocessableEntity,
                    invariant.Code,
                    invariant.Message),
            PaymentNotificationRejectedException rejected =>
                Create(
                    httpContext,
                    StatusCodes.Status502BadGateway,
                    rejected.Code,
                    rejected.Message),
            _ => null
        };

        if (problem is null)
            return false;

        if (exception is IdempotencyInProgressException active)
        {
            httpContext.Response.Headers.RetryAfter =
                active.RetryAfterSeconds.ToString(
                    System.Globalization.CultureInfo.InvariantCulture);
        }

        httpContext.Response.StatusCode = problem.Status;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsync(
            JsonSerializer.Serialize(problem, JsonOptions),
            cancellationToken);
        return true;
    }

    private static ProblemDetailsResponse Create(
        HttpContext context,
        int status,
        string errorCode,
        string detail) =>
        new(
            $"https://onlinelab.local/errors/{errorCode}",
            status switch
            {
                StatusCodes.Status404NotFound => "Enrollment not found",
                StatusCodes.Status409Conflict => "Enrollment state conflict",
                StatusCodes.Status422UnprocessableEntity =>
                    "Enrollment invariant violation",
                StatusCodes.Status502BadGateway => "Invalid upstream response",
                _ => "Enrollment request failed"
            },
            status,
            detail,
            context.Request.Path,
            errorCode,
            System.Diagnostics.Activity.Current?.Id ?? context.TraceIdentifier,
            null);
}
