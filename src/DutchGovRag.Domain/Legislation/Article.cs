namespace DutchGovRag.Domain.Legislation;

/// <summary>An article of a law: the unit that lawyers, and therefore our answers, refer to.</summary>
/// <param name="Label">How the law names it, for example "Artikel 3:4".</param>
/// <param name="Title">The heading after the number; most articles have none.</param>
/// <param name="Path">The headings above the article, from the outermost (chapter) to the innermost.</param>
/// <param name="Blocks">The text in reading order: one block per paragraph or list item, including its number.</param>
/// <param name="Source">Public link to this version of the article.</param>
public sealed record Article(
    string Label,
    string? Title,
    IReadOnlyList<string> Path,
    IReadOnlyList<string> Blocks,
    Uri Source);
