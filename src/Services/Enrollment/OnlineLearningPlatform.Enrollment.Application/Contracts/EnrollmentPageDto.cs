namespace OnlineLearningPlatform.Enrollment.Application.Contracts;

public sealed record EnrollmentPageDto(
    IReadOnlyList<EnrollmentDto> Items,
    int PageSize,
    bool HasNextPage,
    Guid? NextCursor);
