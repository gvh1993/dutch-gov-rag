using System.Net;
using System.Xml.Linq;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Infrastructure.Bwb;

/// <summary>
/// Reads laws from the open data repository behind wetten.overheid.nl. Each law has a manifest that lists all its
/// versions, and one XML file per version.
/// </summary>
internal sealed class BwbLawSource(HttpClient httpClient) : ILawSource
{
    public static readonly Uri BaseAddress = new("https://repository.officiele-overheidspublicaties.nl/bwb/");

    public async Task<LawSourceResult> GetInForceAsync(
        BwbId id, DateOnly date, string? knownFingerprint, CancellationToken cancellationToken)
    {
        if (await GetAsync($"{id}/manifest.xml", cancellationToken) is not { } manifest)
        {
            return new LawSourceResult.Unknown();
        }

        if (BwbManifest.FindInForce(Load(manifest), date) is not { } version)
        {
            return new LawSourceResult.NotInForce();
        }

        // The hash, and not the name of the version: a version can get another file under the same name. Do not calculate the
        // hash of the file to compare them: for files from before about 2021 it is the hash of a compressed copy.
        if (version.Hash == knownFingerprint)
        {
            return new LawSourceResult.Unchanged();
        }

        var file = await GetAsync($"{id}/{version.File}", cancellationToken)
            ?? throw new InvalidDataException($"The manifest of {id} lists '{version.File}', but the file does not exist.");

        return new LawSourceResult.Found(BwbXmlParser.Parse(id, Load(file)), version.Hash);
    }

    /// <returns>The content, or null when it does not exist.</returns>
    private async Task<byte[]?> GetAsync(string path, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync(path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    private static XDocument Load(byte[] content) => XDocument.Load(new MemoryStream(content), LoadOptions.PreserveWhitespace);
}
