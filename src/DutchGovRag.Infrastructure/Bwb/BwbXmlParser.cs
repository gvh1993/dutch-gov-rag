using System.Globalization;
using System.Xml.Linq;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Infrastructure.Bwb;

/// <summary>
/// Converts the BWB XML of one version ("toestand") of a law. Annexes are not included: they number their articles
/// from 1 again, so a citation such as "Artikel 1" would be ambiguous.
/// </summary>
internal static class BwbXmlParser
{
    private const string PublicSite = "https://wetten.overheid.nl/";

    public static Law Parse(BwbId id, XDocument document)
    {
        var root = document.Root ?? throw new InvalidDataException($"The XML of {id} is empty.");
        var law = root.Element("wetgeving") ?? throw new InvalidDataException($"The XML of {id} has no 'wetgeving' element.");
        var title = law.Element("citeertitel") ?? law.Element("intitule")
            ?? throw new InvalidDataException($"The XML of {id} has no title.");
        var validFrom = DateOnly.ParseExact(
            root.Attribute("inwerkingtreding")?.Value ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture);

        // Laws without article links of their own still get a link to the right version.
        var lawSource = new Uri($"{PublicSite}{id}/{validFrom:yyyy-MM-dd}");

        var articles = law.Descendants("wettekst")
            .Descendants("artikel")
            .Where(IsInForce)
            .Select(article => ParseArticle(article, lawSource))
            // Without text, only an editorial note was left, such as "amends another law".
            .Where(article => article.Blocks.Count > 0)
            .ToList();

        return new Law(id, Text(title), validFrom, articles);
    }

    /// <summary>
    /// False when the element or anything around it is repealed ("vervallen") or not in force yet ("nogniet").
    /// Such text is part of the file, but answering with it would be wrong.
    /// </summary>
    private static bool IsInForce(XElement element) =>
        !element.AncestorsAndSelf().Any(e => e.Attribute("status")?.Value is "vervallen" or "nogniet");

    private static Article ParseArticle(XElement article, Uri lawSource)
    {
        var heading = article.Element("kop");
        var number = Join(heading?.Element("label"), heading?.Element("nr"));
        var title = Join(heading?.Element("titel"));

        var path = article.Ancestors()
            .TakeWhile(ancestor => ancestor.Name != "wettekst")
            .Select(ancestor => ancestor.Element("kop"))
            .OfType<XElement>()
            .Reverse()
            .Select(kop => Join(kop.Element("label"), kop.Element("nr"), kop.Element("titel")))
            .ToList();

        var blocks = new List<string>();
        AddBlocks(article, prefix: "", blocks);

        // An article without a number, such as the general provision of the constitution, is known by its title.
        return number.Length > 0
            ? new Article(number, title.Length > 0 ? title : null, path, blocks, FindSource(article) ?? lawSource)
            : new Article(title, null, path, blocks, FindSource(article) ?? lawSource);
    }

    /// <summary>Builds the link from the Juriconnect reference (jci), the standard for links to Dutch legislation.</summary>
    private static Uri? FindSource(XElement article)
    {
        var reference = article.Elements("meta-data").Elements("jcis").Elements("jci")
            .Select(jci => jci.Attribute("verwijzing")?.Value)
            .FirstOrDefault(value => value?.StartsWith("jci1.3:", StringComparison.Ordinal) is true);

        return reference is null ? null : new Uri(PublicSite + reference);
    }

    /// <summary>
    /// Adds the text below <paramref name="parent"/>, one block per paragraph or list item.
    /// The <paramref name="prefix"/>, the number of the paragraph or list item, goes before its first text.
    /// </summary>
    private static void AddBlocks(XElement parent, string prefix, List<string> blocks)
    {
        foreach (var child in parent.Elements().Where(IsInForce))
        {
            switch (child.Name.LocalName)
            {
                case "kop" or "meta-data" or "lidnr" or "li.nr":
                    break;

                case "lijst":
                    AddBlocks(child, prefix: "", blocks);
                    break;

                case "lid":
                    AddBlocks(child, Join(child.Element("lidnr")), blocks);
                    break;

                case "li":
                    AddBlocks(child, Join(child.Element("li.nr")), blocks);
                    break;

                // Paragraphs, and anything unexpected: keeping text without its layout is better than losing it silently.
                default:
                    var text = Text(child);
                    if (text.Length > 0)
                    {
                        blocks.Add(prefix.Length > 0 ? $"{prefix} {text}" : text);
                        prefix = "";
                    }

                    break;
            }
        }
    }

    private static string Join(params XElement?[] elements) =>
        string.Join(' ', elements.OfType<XElement>().Select(Text).Where(text => text.Length > 0));

    /// <summary>
    /// The text of an element with normalized whitespace, without metadata and without editorial notes that replace
    /// the text of the law ("not in force yet"). Other editorial notes explain when the text applies, so they stay.
    /// </summary>
    private static string Text(XElement element)
    {
        var text = string.Concat(element.DescendantNodes()
            .OfType<XText>()
            .Where(node => !node.Ancestors()
                .TakeWhile(ancestor => ancestor != element)
                .Any(ancestor => ancestor.Name == "meta-data"
                    || (ancestor.Name == "redactie" && ancestor.Attribute("type")?.Value == "vervanging")))
            .Select(node => node.Value));

        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
