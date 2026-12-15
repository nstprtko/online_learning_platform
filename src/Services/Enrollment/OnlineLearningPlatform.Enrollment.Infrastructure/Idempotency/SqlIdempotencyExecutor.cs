using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OnlineLearningPlatform.Enrollment.Application.Idempotency;
using OnlineLearningPlatform.Enrollment.Infrastructure.Persistence;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Idempotency;

internal sealed class SqlIdempotencyExecutor : IIdempotencyExecutor
{
    private static readonly TimeSpan RecordLifetime = TimeSpan.FromHours(24);
    private readonly EnrollmentDbContext _dbContext;

    public SqlIdempotencyExecutor(EnrollmentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IdempotencyExecutionResult> ExecuteAsync(
        string operation,
        Guid idempotencyKey,
        string canonicalRequest,
        Func<CancellationToken, Task<IdempotencyResponse>> execute,
        CancellationToken cancellationToken = default)
    {
        var requestHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(canonicalRequest)));
        var now = DateTimeOffset.UtcNow;
        var claim = await ClaimAsync(
            operation, idempotencyKey, requestHash, now, cancellationToken);

        if (claim.CompletedResponse is not null)
            return new IdempotencyExecutionResult(claim.CompletedResponse, true);

        if (claim.IsInProgress)
            throw new IdempotencyInProgressException();

        await using var transaction = _dbContext.Database.IsRelational()
            ? await _dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var response = await execute(cancellationToken);
            var current = await _dbContext.IdempotencyRequests.SingleAsync(
                item =>
                    item.Operation == operation &&
                    item.IdempotencyKey == idempotencyKey,
                cancellationToken);

            if (current.ProcessingToken != claim.ProcessingToken ||
                current.LeaseExpiresAtUtc <= DateTimeOffset.UtcNow)
            {
                throw new InvalidOperationException(
                    "The idempotency claim is no longer owned by this request.");
            }

            current.State = "Completed";
            current.ResponseStatusCode = response.StatusCode;
            current.ResponseBody = response.Body;
            var responseHeaders = new Dictionary<string, string>(response.Headers)
            {
                ["Content-Type"] = response.ContentType
            };
            current.ResponseHeaders = JsonSerializer.Serialize(responseHeaders);
            current.UpdatedAtUtc = DateTimeOffset.UtcNow;

            await _dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);

            return new IdempotencyExecutionResult(response, false);
        }
        catch
        {
            if (transaction is not null)
                await transaction.RollbackAsync(cancellationToken);

            throw;
        }
    }

    private async Task<ClaimResult> ClaimAsync(
        string operation,
        Guid idempotencyKey,
        string requestHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var existing = await _dbContext.IdempotencyRequests
            .SingleOrDefaultAsync(
                item =>
                    item.Operation == operation &&
                    item.IdempotencyKey == idempotencyKey,
                cancellationToken);

        if (existing is not null)
        {
            if (existing.ExpiresAtUtc <= now)
            {
                _dbContext.IdempotencyRequests.Remove(existing);
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            else
            {
                if (!string.Equals(
                        existing.RequestPayloadHash,
                        requestHash,
                        StringComparison.Ordinal))
                {
                    throw new IdempotencyPayloadMismatchException();
                }

                if (existing.State == "Completed")
                    return new ClaimResult(null, ToResponse(existing), false);

                if (existing.LeaseExpiresAtUtc > now)
                    return new ClaimResult(null, null, true);

                _dbContext.IdempotencyRequests.Remove(existing);
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        var processingToken = Guid.NewGuid();
        var expiresAt = now.Add(RecordLifetime);
        var request = new IdempotencyRequest
        {
            Operation = operation,
            IdempotencyKey = idempotencyKey,
            RequestPayloadHash = requestHash,
            State = "InProgress",
            ProcessingToken = processingToken,
            LeaseExpiresAtUtc = expiresAt,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            ExpiresAtUtc = expiresAt
        };

        _dbContext.IdempotencyRequests.Add(request);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            _dbContext.Entry(request).State = EntityState.Detached;
            var raced = await _dbContext.IdempotencyRequests
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    item =>
                        item.Operation == operation &&
                        item.IdempotencyKey == idempotencyKey,
                    cancellationToken);

            if (raced is null)
                throw;

            if (!string.Equals(
                    raced.RequestPayloadHash,
                    requestHash,
                    StringComparison.Ordinal))
            {
                throw new IdempotencyPayloadMismatchException();
            }

            if (raced.State == "Completed")
                return new ClaimResult(null, ToResponse(raced), false);

            return new ClaimResult(null, null, true);
        }

        return new ClaimResult(processingToken, null, false);
    }

    private static IdempotencyResponse ToResponse(IdempotencyRequest request)
    {
        if (request.ResponseStatusCode is null || request.ResponseHeaders is null)
        {
            throw new InvalidOperationException(
                "A completed idempotency record is missing its response snapshot.");
        }

        var headers = JsonSerializer.Deserialize<Dictionary<string, string>>(
            request.ResponseHeaders);
        if (headers is null)
        {
            throw new InvalidOperationException(
                "The idempotency response headers could not be read.");
        }

        if (!headers.TryGetValue("Content-Type", out var contentType))
        {
            throw new InvalidOperationException(
                "The idempotency response snapshot is missing its content type.");
        }

        headers.Remove("Content-Type");
        return new IdempotencyResponse(
            request.ResponseStatusCode.Value,
            contentType,
            request.ResponseBody,
            headers);
    }

    private sealed record ClaimResult(
        Guid? ProcessingToken,
        IdempotencyResponse? CompletedResponse,
        bool IsInProgress);
}
