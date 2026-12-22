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
    public void FindFileInForce_ShouldSelectVersionByDate(string date, string expected) =>
        BwbManifest.FindFileInForce(Manifest, DateOnly.Parse(date)).Should().Be(expected);

    [Test]
    public void FindFileInForce_GivenCorrectedVersion_ShouldSelectCorrection() =>
        BwbManifest.FindFileInForce(Manifest, new DateOnly(2026, 6, 1)).Should().Be("2026-01-01_1/xml/corrected.xml");

    [Test]
    public void FindFileInForce_GivenDateBeforeFirstVersion_ShouldBeNull() =>
        BwbManifest.FindFileInForce(Manifest, new DateOnly(2019, 12, 31)).Should().BeNull();

    private static XElement Version(string label, string from, string until, string visibleFrom, string file) =>
        new("expression",
            new XAttribute("label", label),
            new XElement("metadata",
                new XElement("datum_inwerkingtreding", from),
                new XElement("einddatum", until),
                new XElement("zichtdatum_start", visibleFrom)),
            new XElement("manifestation",
                new XAttribute("label", "xml"),
                new XElement("item", new XAttribute("label", file), new XAttribute("_deleted", "false"))));
}
