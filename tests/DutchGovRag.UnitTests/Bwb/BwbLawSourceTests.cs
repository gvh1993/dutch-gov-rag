using System.Net;
using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using DutchGovRag.Infrastructure.Bwb;

namespace DutchGovRag.UnitTests.Bwb;

public class BwbLawSourceTests
{
    private const string File = """<toestand inwerkingtreding="2026-01-01"><wetgeving><citeertitel>Testwet</citeertitel></wetgeving></toestand>""";

    private const string Hash = "hash of the file";

    private const string Manifest = $"""
        <work><expression label="v1">
          <metadata><datum_inwerkingtreding>2026-01-01</datum_inwerkingtreding><einddatum>9999-12-31</einddatum><zichtdatum_start>2026-01-01</zichtdatum_start></metadata>
          <manifestation label="xml"><metadata><hashcode>{Hash}</hashcode></metadata><item label="law.xml" /></manifestation>
        </expression></work>
        """;

    private static readonly BwbId Id = new("BWBR0000001");
    private static readonly DateOnly Date = new(2026, 6, 1);

    [Test]
    public async Task GetInForce_GivenNoOrAnotherFingerprint_ShouldReturnTheLawWithItsHash()
    {
        var source = CreateSource(Manifest, File, out _);

        foreach (var known in new[] { null, "another" })
        {
            var found = (await source.GetInForceAsync(Id, Date, known, CancellationToken.None)).Should().BeOfType<LawSourceResult.Found>().Subject;
            found.Law.Title.Should().Be("Testwet");
            found.Fingerprint.Should().Be(Hash);
        }
    }

    [Test]
    public async Task GetInForce_GivenTheKnownFingerprint_ShouldNotDownloadTheText()
    {
        var source = CreateSource(Manifest, File, out var requests);

        var result = await source.GetInForceAsync(Id, Date, Hash, CancellationToken.None);

        result.Should().BeOfType<LawSourceResult.Unchanged>();
        requests.Should().Equal($"/bwb/{Id}/manifest.xml");
    }

    [Test]
    public async Task GetInForce_GivenVersionWithoutItsFile_ShouldThrow()
    {
        var source = CreateSource(Manifest, file: null, out _);

        var get = () => source.GetInForceAsync(Id, Date, knownFingerprint: null, CancellationToken.None);

        await get.Should().ThrowAsync<InvalidDataException>();
    }

    [Test]
    public async Task GetInForce_GivenNoManifest_ShouldBeUnknown()
    {
        var source = CreateSource(manifest: null, File, out _);

        (await source.GetInForceAsync(Id, Date, knownFingerprint: null, CancellationToken.None)).Should().BeOfType<LawSourceResult.Unknown>();
    }

    [Test]
    public async Task GetInForce_GivenDateBeforeTheFirstVersion_ShouldBeNotInForce()
    {
        var source = CreateSource(Manifest, File, out _);

        var result = await source.GetInForceAsync(Id, new DateOnly(2025, 12, 31), knownFingerprint: null, CancellationToken.None);

        result.Should().BeOfType<LawSourceResult.NotInForce>();
    }

    private static BwbLawSource CreateSource(string? manifest, string? file, out List<string> requests)
    {
        var handler = new StubRepository(manifest, file);
        requests = handler.Requests;

        return new BwbLawSource(new HttpClient(handler) { BaseAddress = BwbLawSource.BaseAddress });
    }

    private sealed class StubRepository(string? manifest, string? file) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Requests.Add(path);
            var content = path.EndsWith("/manifest.xml", StringComparison.Ordinal) ? manifest
                : path.EndsWith("/v1/xml/law.xml", StringComparison.Ordinal) ? file
                : null;

            return Task.FromResult(content is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage { Content = new StringContent(content) });
        }
    }
}
