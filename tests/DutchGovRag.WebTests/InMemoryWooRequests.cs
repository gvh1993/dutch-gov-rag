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

    public Task<ReviewResult?> ReviewAsync(Guid id, Func<WooRequest, ReviewResult> review, CancellationToken cancellationToken) =>
        Task.FromResult(_requests.TryGetValue(id, out var request) ? review(request) : null);
}
