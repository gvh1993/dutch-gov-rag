using System.Collections.Concurrent;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.IntegrationTests.Infrastructure;

/// <summary>Laws that a test adds itself. Use another id in every test, because the database is shared.</summary>
public sealed class FakeLawSource : ILawSource
{
    private readonly ConcurrentDictionary<BwbId, Law> _laws = new();

    /// <summary>Adds or replaces a law with one article per text.</summary>
    public void Set(string id, string title, params string[] articles)
    {
        var lawId = new BwbId(id);
        _laws[lawId] = new Law(lawId, title, new DateOnly(2026, 1, 1),
            [.. articles.Select((text, index) => new Article(
                $"Artikel {index + 1}", null, [], [text], new Uri($"https://wetten.overheid.nl/{id}#{index + 1}")))]);
    }

    public Task<Law?> GetInForceAsync(BwbId id, DateOnly date, CancellationToken cancellationToken) =>
        Task.FromResult(_laws.GetValueOrDefault(id));
}
