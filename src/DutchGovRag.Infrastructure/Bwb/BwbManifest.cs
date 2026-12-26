using System.Globalization;
using System.Xml.Linq;

namespace DutchGovRag.Infrastructure.Bwb;

/// <summary>Selects a version from the manifest of a law.</summary>
internal static class BwbManifest
{
    /// <summary>
    /// Finds the version in force on <paramref name="date"/>, or null when the manifest says that there is none. The
    /// latest item that the manifest names is not used, because nothing guarantees that it is in force yet.
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// The manifest cannot be understood. Not the same as null: that removes the text of a law from the assistant.
    /// </exception>
    public static BwbVersion? FindInForce(XDocument manifest, DateOnly date)
    {
        var versions = manifest.Descendants("expression").ToList();
        if (versions.Count == 0)
        {
            throw new InvalidDataException("The manifest has no versions.");
        }

        var inForce = versions.Where(version => IsInForce(version, date)).ToList();

        return inForce.Count == 0 ? null : ReadVersion(FindLatestCorrection(inForce));
    }

    private static bool IsInForce(XElement version, DateOnly date)
    {
        // Read both before comparing, so a version without one of them is always noticed.
        var from = ReadDate(version, "datum_inwerkingtreding");
        var until = ReadDate(version, "einddatum");

        return from <= date && date <= until;
    }

    /// <summary>Corrections made afterwards give several versions for the same period. The one that became visible last counts.</summary>
    private static XElement FindLatestCorrection(IEnumerable<XElement> versions) =>
        versions
            .Where(version => FindXmlFile(version) is not null)
            .MaxBy(version => ReadDate(version, "zichtdatum_start"))
        ?? throw new InvalidDataException("The manifest has no XML file for the version in force.");

    private static BwbVersion ReadVersion(XElement version)
    {
        var label = version.Attribute("label")?.Value;
        var hash = FindXml(version)?.Element("metadata")?.Element("hashcode")?.Value;

        // Two versions without a hash would look the same, and the law would never be refreshed again.
        if (string.IsNullOrWhiteSpace(hash))
        {
            throw new InvalidDataException($"The manifest has no hash for version '{label}'.");
        }

        return new BwbVersion($"{label}/xml/{FindXmlFile(version)}", hash);
    }

    private static string? FindXmlFile(XElement version) =>
        FindXml(version)?.Elements("item")
            .FirstOrDefault(item => item.Attribute("_deleted")?.Value != "true")
            ?.Attribute("label")?.Value;

    private static XElement? FindXml(XElement version) =>
        version.Elements("manifestation").FirstOrDefault(manifestation => manifestation.Attribute("label")?.Value == "xml");

    private static DateOnly ReadDate(XElement version, string name) =>
        DateOnly.TryParseExact(
            version.Element("metadata")?.Element(name)?.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new InvalidDataException($"Version '{version.Attribute("label")?.Value}' in the manifest has no valid '{name}'.");
}

/// <param name="File">The path of the XML file, relative to the law.</param>
/// <param name="Hash">The hash that the manifest gives for that file. It changes when the file does.</param>
internal sealed record BwbVersion(string File, string Hash);
