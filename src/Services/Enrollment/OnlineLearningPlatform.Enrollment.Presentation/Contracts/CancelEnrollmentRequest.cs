using System.ComponentModel.DataAnnotations;

namespace OnlineLearningPlatform.Enrollment.Presentation.Contracts;

public sealed record CancelEnrollmentRequest(
    [param: Required]
    [param: StringLength(250, MinimumLength = 3)]
    [param: RegularExpression(@"^[^\x00]*$")]
    string Reason);
