using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Domain.WooRequests;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>Stores requests in PostgreSQL. Entries of a log are only ever added.</summary>
internal sealed class PostgresWooRequestStore(IDbContextFactory<RagDbContext> contextFactory) : IWooRequestStore
{
    public async Task AddAsync(WooRequest request, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        context.WooRequests.Add(request);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<WooRequest?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await FindAsync(context, id, cancellationToken);
    }

    public async Task<IReadOnlyList<WooRequestSummary>> ListAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        // The deadline is never earlier for a mail that was received later, so this is also the order of the deadlines.
        return await context.WooRequests
            .OrderBy(request => request.Status == WooRequestStatus.ToReview ? 0 : request.Status == WooRequestStatus.Approved ? 1 : 2)
            .ThenBy(request => request.ReceivedOn).ThenBy(request => request.Id)
            .Select(request => new WooRequestSummary(request.Id, request.Applicant, request.Mail.Subject, request.ReceivedOn, request.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task<ReviewResult?> ReviewAsync(Guid id, Func<WooRequest, ReviewResult> review, CancellationToken cancellationToken)
    {
        while (true)
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            if (await FindAsync(context, id, cancellationToken) is not { } request)
            {
                return null;
            }

            var result = review(request);
            try
            {
                await context.SaveChangesAsync(cancellationToken);

                return result;
            }
            catch (DbUpdateException exception) when (IsConflict(exception))
            {
                // Someone else saved this request after we read it. A request can only be reviewed once, so this ends.
            }
        }
    }

    /// <summary>The row has another version, or the log already has an entry with the same number. It depends on which one is saved first.</summary>
    private static bool IsConflict(DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException
        || exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static Task<WooRequest?> FindAsync(RagDbContext context, Guid id, CancellationToken cancellationToken) =>
        context.WooRequests.AsSingleQuery().SingleOrDefaultAsync(request => request.Id == id, cancellationToken);
}
