using System.ComponentModel.DataAnnotations;

namespace OnlineLearningPlatform.Enrollment.Presentation.Contracts;

public sealed record CreateEnrollmentRequest(
    [param: Required] Guid? StudentId,
    [param: Required] Guid? CourseId,
    [param: MaxLength(20)]
    [param: RegularExpression("^(web|mobile|partner)$")]
    string? Source = null);
