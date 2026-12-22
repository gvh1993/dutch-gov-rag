using System.Net;
using System.Xml.Linq;
using DutchGovRag.Application.Features.Ingestion;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Infrastructure.Bwb;

/// <summary>
/// Reads laws from the open data repository behind wetten.overheid.nl. Each law has a manifest that lists all its
/// versions, and one XML file per version.
/// </summary>
internal sealed class BwbLawSource(HttpClient httpClient) : ILawSource
{
    public static readonly Uri BaseAddress = new("https://repository.officiele-overheidspublicaties.nl/bwb/");

    public async Task<Law?> GetInForceAsync(BwbId id, DateOnly date, CancellationToken cancellationToken)
    {
        var manifest = await GetXmlAsync($"{id}/manifest.xml", cancellationToken);
        if (manifest is null || BwbManifest.FindFileInForce(manifest, date) is not { } file)
        {
            return null;
        }

        var document = await GetXmlAsync($"{id}/{file}", cancellationToken)
            ?? throw new InvalidDataException($"The manifest of {id} lists '{file}', but the file does not exist.");

        return BwbXmlParser.Parse(id, document);
    }

    private async Task<XDocument?> GetXmlAsync(string path, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await XDocument.LoadAsync(stream, LoadOptions.PreserveWhitespace, cancellationToken);
    }
}
