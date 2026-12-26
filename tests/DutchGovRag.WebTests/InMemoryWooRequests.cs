using System.Collections.Concurrent;
using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.WebTests;

/// <summary>Takes the place of the database. The integration tests check the real one.</summary>
internal sealed class InMemoryWooRequests : IWooRequestStore
{
    private readonly ConcurrentDictionary<Guid, WooRequest> _requests = new();

    public Task AddAsync(WooRequest request, CancellationToken cancellationToken)
    {
        _requests[request.Id] = request;

        return Task.CompletedTask;
    }

    public Task<WooRequest?> FindAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(_requests.GetValueOrDefault(id));

    public Task<IReadOnlyList<WooRequestSummary>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WooRequestSummary>>([.. _requests.Values.Select(request =>
            new WooRequestSummary(request.Id, request.Applicant, request.Mail.Subject, request.ReceivedOn, request.Status))]);

    public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);

    /// <summary>What the application asked to delete. The integration tests check that a real database does it.</summary>
    public ConcurrentQueue<DateTimeOffset> Deletions { get; } = new();

    public Task<int> DeleteReviewedBeforeAsync(DateTimeOffset moment, CancellationToken cancellationToken)
    {
        Deletions.Enqueue(moment);

        return Task.FromResult(0);
    }
}
