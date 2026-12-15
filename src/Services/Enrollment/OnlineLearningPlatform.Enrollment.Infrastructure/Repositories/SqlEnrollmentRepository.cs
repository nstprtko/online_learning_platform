using Microsoft.EntityFrameworkCore;
using OnlineLearningPlatform.Enrollment.Application.Contracts;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Queries;
using OnlineLearningPlatform.Enrollment.Infrastructure.Persistence;
using EnrollmentAggregate = OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Repositories;

internal sealed class SqlEnrollmentRepository :
    IEnrollmentRepository,
    IEnrollmentQueries
{
    private readonly EnrollmentDbContext _dbContext;

    public SqlEnrollmentRepository(EnrollmentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task AddAsync(
        EnrollmentAggregate enrollment,
        CancellationToken cancellationToken = default)
    {
        _dbContext.Enrollments.Add(enrollment);
        return Task.CompletedTask;
    }

    public Task<EnrollmentAggregate?> GetTrackedByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default) =>
        _dbContext.Enrollments.SingleOrDefaultAsync(
            enrollment => enrollment.Id == id,
            cancellationToken);

    public Task UpdateAsync(
        EnrollmentAggregate enrollment,
        CancellationToken cancellationToken = default)
    {
        _dbContext.Entry(enrollment).State = EntityState.Modified;
        return Task.CompletedTask;
    }

    public async Task<EnrollmentDto?> GetByIdAsync(
        Guid enrollmentId,
        CancellationToken cancellationToken = default)
    {
        var enrollment = await _dbContext.Enrollments
            .AsNoTracking()
            .Where(item => item.Id == enrollmentId)
            .Select(item => new EnrollmentDto(
                item.Id,
                item.StudentId,
                item.CourseId,
                item.IsActive ? "Active" : "Cancelled",
                item.IsActive,
                item.CancellationReason))
            .SingleOrDefaultAsync(cancellationToken);

        return enrollment;
    }

    public async Task<EnrollmentPageDto> ListAsync(
        EnrollmentQuery query,
        CancellationToken cancellationToken = default)
    {
        var enrollments = _dbContext.Enrollments.AsNoTracking().AsQueryable();

        if (query.StudentId is Guid studentId)
            enrollments = enrollments.Where(item => item.StudentId == studentId);

        if (query.CourseId is Guid courseId)
            enrollments = enrollments.Where(item => item.CourseId == courseId);

        if (query.Status is not null)
        {
            var isActive = query.Status == "Active";
            enrollments = enrollments.Where(item => item.IsActive == isActive);
        }

        if (query.After is Guid cursor)
        {
            enrollments = enrollments.Where(
                item => item.Id.CompareTo(cursor) > 0);
        }

        var items = await enrollments
            .OrderBy(item => item.Id)
            .Take(query.PageSize + 1)
            .Select(item => new EnrollmentDto(
                item.Id,
                item.StudentId,
                item.CourseId,
                item.IsActive ? "Active" : "Cancelled",
                item.IsActive,
                item.CancellationReason))
            .ToListAsync(cancellationToken);

        var hasNextPage = items.Count > query.PageSize;
        if (hasNextPage)
            items.RemoveAt(items.Count - 1);

        Guid? nextCursor = hasNextPage ? items[^1].EnrollmentId : null;
        return new EnrollmentPageDto(items, query.PageSize, hasNextPage, nextCursor);
    }

    public Task<bool> HasAccessAsync(
        Guid studentId,
        Guid courseId,
        CancellationToken cancellationToken = default) =>
        _dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                enrollment =>
                    enrollment.StudentId == studentId &&
                    enrollment.CourseId == courseId &&
                    enrollment.IsActive,
                cancellationToken);

}
