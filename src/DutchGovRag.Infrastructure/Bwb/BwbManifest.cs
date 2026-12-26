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
        var inForce = versions
            .Where(version => Date(version, "datum_inwerkingtreding") <= date && date <= Date(version, "einddatum"))
            .ToList();

        // Corrections made afterwards give several versions for the same period. The one that became visible last counts.
        var latest = inForce
            .Where(version => XmlFile(version) is not null)
            .MaxBy(version => Date(version, "zichtdatum_start"));

        if (latest is not null)
        {
            var label = latest.Attribute("label")?.Value;
            var hash = XmlManifestation(latest)?.Element("metadata")?.Element("hashcode")?.Value;

            // Two versions without a hash would look the same, and the law would never be refreshed again.
            return string.IsNullOrWhiteSpace(hash)
                ? throw new InvalidDataException($"The manifest has no hash for version '{label}'.")
                : new BwbVersion($"{label}/xml/{XmlFile(latest)}", hash);
        }

        return inForce.Count == 0 && versions.Count > 0 && versions.All(HasPeriod)
            ? null
            : throw new InvalidDataException($"The manifest does not tell which version is in force on {date:yyyy-MM-dd}.");
    }

    private static bool HasPeriod(XElement version) =>
        Date(version, "datum_inwerkingtreding") is not null && Date(version, "einddatum") is not null;

    private static string? XmlFile(XElement version) =>
        XmlManifestation(version)?.Elements("item")
            .FirstOrDefault(item => item.Attribute("_deleted")?.Value != "true")
            ?.Attribute("label")?.Value;

    private static XElement? XmlManifestation(XElement version) =>
        version.Elements("manifestation").FirstOrDefault(manifestation => manifestation.Attribute("label")?.Value == "xml");

    private static DateOnly? Date(XElement version, string name) =>
        DateOnly.TryParseExact(
            version.Element("metadata")?.Element(name)?.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}

/// <param name="File">The path of the XML file, relative to the law.</param>
/// <param name="Hash">The hash that the manifest gives for that file. It changes when the file does.</param>
internal sealed record BwbVersion(string File, string Hash);
