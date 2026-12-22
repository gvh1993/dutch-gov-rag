using System.Globalization;
using System.Xml.Linq;

namespace DutchGovRag.Infrastructure.Bwb;

/// <summary>Selects a version from the manifest of a law.</summary>
internal static class BwbManifest
{
    /// <summary>
    /// Finds the path, relative to the law, of the version in force on <paramref name="date"/>. The latest item
    /// that the manifest names is not used, because nothing guarantees that it is in force yet.
    /// </summary>
    public static string? FindFileInForce(XDocument manifest, DateOnly date)
    {
        // Corrections made afterwards give several versions for the same period. The one that became visible last counts.
        var version = manifest.Descendants("expression")
            .Where(expression => Date(expression, "datum_inwerkingtreding") <= date && date <= Date(expression, "einddatum"))
            .Where(expression => XmlFile(expression) is not null)
            .MaxBy(expression => Date(expression, "zichtdatum_start"));

        return version is null ? null : $"{version.Attribute("label")?.Value}/xml/{XmlFile(version)}";
    }

    private static string? XmlFile(XElement expression) =>
        expression.Elements("manifestation")
            .Where(manifestation => manifestation.Attribute("label")?.Value == "xml")
            .Elements("item")
            .FirstOrDefault(item => item.Attribute("_deleted")?.Value != "true")
            ?.Attribute("label")?.Value;

    private static DateOnly? Date(XElement expression, string name) =>
        DateOnly.TryParseExact(
            expression.Element("metadata")?.Element(name)?.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}
