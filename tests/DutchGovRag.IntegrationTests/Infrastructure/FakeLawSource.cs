using System.Collections.Concurrent;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.IntegrationTests.Infrastructure;

/// <summary>Laws that a test adds itself. Use another id in every test, because the database is shared.</summary>
public sealed class FakeLawSource : ILawSource
{
    private readonly ConcurrentDictionary<BwbId, LawSourceResult> _laws = new();

    /// <summary>Adds or replaces a law with one article per text.</summary>
    public void Set(string id, string title, params string[] articles)
    {
        var lawId = new BwbId(id);
        var law = new Law(lawId, title, new DateOnly(2026, 1, 1),
            [.. articles.Select((text, index) => new Article(
                $"Artikel {index + 1}", null, [], [text], new Uri($"https://wetten.overheid.nl/{id}#{index + 1}")))]);
        _laws[lawId] = new LawSourceResult.Found(law, Fingerprint: string.Join('|', articles));
    }

    public void Repeal(string id) => _laws[new BwbId(id)] = new LawSourceResult.NotInForce();

    public Task<LawSourceResult> GetInForceAsync(BwbId id, DateOnly date, string? knownFingerprint, CancellationToken cancellationToken) =>
        Task.FromResult(_laws.GetValueOrDefault(id) switch
        {
            null => new LawSourceResult.Unknown(),
            LawSourceResult.Found found when found.Fingerprint == knownFingerprint => new LawSourceResult.Unchanged(),
            var result => result,
        });
}
