using System.Xml.Linq;
using AwesomeAssertions;
using DutchGovRag.Infrastructure.Bwb;

namespace DutchGovRag.UnitTests.Bwb;

public class BwbManifestTests
{
    private static readonly XDocument Manifest = new(new XElement("work",
        new XAttribute("_latestItem", "2027-01-01_0/xml/future.xml"),
        Version("2020-01-01_0", "2020-01-01", "2025-12-31", visibleFrom: "2020-01-01", "old.xml"),
        Version("2026-01-01_1", "2026-01-01", "2026-12-31", visibleFrom: "2026-03-01", "corrected.xml"),
        Version("2026-01-01_0", "2026-01-01", "2026-12-31", visibleFrom: "2026-01-01", "original.xml"),
        Version("2027-01-01_0", "2027-01-01", "9999-12-31", visibleFrom: "2027-01-01", "future.xml")));

    [Test]
    [Arguments("2025-12-31", "2020-01-01_0/xml/old.xml")]
    [Arguments("2027-01-01", "2027-01-01_0/xml/future.xml")]
    public void FindInForce_ShouldSelectVersionByDate(string date, string expected) =>
        BwbManifest.FindInForce(Manifest, DateOnly.Parse(date)).Should().Be(new BwbVersion(expected, $"hash of {expected.Split('/')[^1]}"));

    [Test]
    public void FindInForce_GivenCorrectedVersion_ShouldSelectCorrection() =>
        BwbManifest.FindInForce(Manifest, new DateOnly(2026, 6, 1))!.File.Should().Be("2026-01-01_1/xml/corrected.xml");

    [Test]
    public void FindInForce_GivenDateBeforeFirstVersion_ShouldBeNull() =>
        BwbManifest.FindInForce(Manifest, new DateOnly(2019, 12, 31)).Should().BeNull();

    [Test]
    public void FindInForce_GivenRepealedLaw_ShouldBeNull()
    {
        var manifest = new XDocument(new XElement("work", Version("2020-01-01_0", "2020-01-01", "2025-12-31", visibleFrom: "2020-01-01", "old.xml")));

        BwbManifest.FindInForce(manifest, new DateOnly(2026, 1, 1)).Should().BeNull();
    }

    /// <summary>"Not in force" removes the text of a law, so it must not be the answer when the manifest is unclear.</summary>
    [Test]
    [Arguments("expression")]
    [Arguments("datum_inwerkingtreding")]
    [Arguments("einddatum")]
    [Arguments("item")]
    [Arguments("hashcode")]
    public void FindInForce_GivenManifestWithoutWhatIsNeeded_ShouldThrow(string missing)
    {
        var version = Version("2026-01-01_0", "2026-01-01", "9999-12-31", visibleFrom: "2026-01-01", "law.xml");
        var manifest = new XDocument(new XElement("work", version));
        manifest.Descendants(missing).Remove();

        var find = () => BwbManifest.FindInForce(manifest, new DateOnly(2026, 6, 1));

        find.Should().Throw<InvalidDataException>();
    }

    [Test]
    public void FindInForce_GivenFutureVersionWithoutEndDate_ShouldThrow()
    {
        var manifest = new XDocument(new XElement("work", Version("2027-01-01_0", "2027-01-01", "", visibleFrom: "2027-01-01", "future.xml")));

        var find = () => BwbManifest.FindInForce(manifest, new DateOnly(2026, 6, 1));

        find.Should().Throw<InvalidDataException>();
    }

    [Test]
    public void FindInForce_GivenEmptyHash_ShouldThrow()
    {
        var manifest = new XDocument(Manifest);
        foreach (var hash in manifest.Descendants("hashcode"))
        {
            hash.Value = "";
        }

        var find = () => BwbManifest.FindInForce(manifest, new DateOnly(2026, 6, 1));

        find.Should().Throw<InvalidDataException>();
    }

    private static XElement Version(string label, string from, string until, string visibleFrom, string file) =>
        new("expression",
            new XAttribute("label", label),
            new XElement("metadata",
                new XElement("datum_inwerkingtreding", from),
                new XElement("einddatum", until),
                new XElement("zichtdatum_start", visibleFrom)),
            new XElement("manifestation",
                new XAttribute("label", "xml"),
                new XElement("metadata", new XElement("hashcode", $"hash of {file}")),
                new XElement("item", new XAttribute("label", file), new XAttribute("_deleted", "false"))));
}
