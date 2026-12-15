using Microsoft.AspNetCore.Mvc;
using OnlineLearningPlatform.Enrollment.Presentation.Contracts;

namespace OnlineLearningPlatform.Enrollment.Presentation.ErrorHandling;

internal static class EnrollmentValidationProblem
{
    public static IActionResult Create(ActionContext context)
    {
        var errors = context.ModelState
            .Where(item => item.Value?.Errors.Count > 0)
            .ToDictionary(
                item => item.Key,
                item => item.Value!.Errors
                    .Select(error =>
                        string.IsNullOrWhiteSpace(error.ErrorMessage)
                            ? "The supplied value is invalid."
                            : error.ErrorMessage)
                    .ToArray());

        var response = new ProblemDetailsResponse(
            "https://onlinelab.local/errors/validation.contract_violation",
            "Input contract validation error",
            StatusCodes.Status400BadRequest,
            "One or more request fields do not meet the API contract.",
            context.HttpContext.Request.Path,
            "validation.contract_violation",
            System.Diagnostics.Activity.Current?.Id ??
                context.HttpContext.TraceIdentifier,
            errors);
        var result = new ObjectResult(response)
        {
            StatusCode = StatusCodes.Status400BadRequest
        };
        result.ContentTypes.Add("application/problem+json");
        return result;
    }
}
