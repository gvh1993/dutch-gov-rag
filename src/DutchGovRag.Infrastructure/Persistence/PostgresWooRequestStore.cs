using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Domain.WooRequests;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>Stores requests in PostgreSQL. Entries of a log are only ever added, until the whole request is deleted.</summary>
internal sealed class PostgresWooRequestStore(RagDbContext context) : IWooRequestStore
{
    public async Task AddAsync(WooRequest request, CancellationToken cancellationToken)
    {
        context.WooRequests.Add(request);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<WooRequest?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.WooRequests.AsSingleQuery().SingleOrDefaultAsync(request => request.Id == id, cancellationToken);

    public async Task<IReadOnlyList<WooRequestSummary>> ListAsync(CancellationToken cancellationToken) =>
        // The deadline is never earlier for a mail that was received later, so this is also the order of the deadlines.
        await context.WooRequests
            .OrderBy(request => request.Status == WooRequestStatus.ToReview ? 0 : request.Status == WooRequestStatus.Approved ? 1 : 2)
            .ThenBy(request => request.ReceivedOn).ThenBy(request => request.Id)
            .Select(request => new WooRequestSummary(request.Id, request.Applicant, request.Mail.Subject, request.ReceivedOn, request.Status))
            .ToListAsync(cancellationToken);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);

            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Someone else already took the next number in the log. Forget our changes, so the next read gets theirs.
            context.ChangeTracker.Clear();

            return false;
        }
    }

    // The database deletes the log and the problems of a request together with the request (cascade).
    public Task<int> DeleteReviewedBeforeAsync(DateTimeOffset moment, CancellationToken cancellationToken) =>
        context.WooRequests
            .Where(request => request.Log.Any(entry =>
                (entry.Action == WooRequestAction.Approved || entry.Action == WooRequestAction.Rejected) && entry.At < moment))
            .ExecuteDeleteAsync(cancellationToken);
}
