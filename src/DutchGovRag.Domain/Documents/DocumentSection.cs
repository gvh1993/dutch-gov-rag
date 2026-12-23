namespace DutchGovRag.Domain.Documents;

/// <summary>A part of a document with its own heading: the unit that answers refer to.</summary>
/// <param name="Heading">For example "2. Termijnen".</param>
/// <param name="Paragraphs">The text in reading order.</param>
public sealed record DocumentSection(string Heading, IReadOnlyList<string> Paragraphs);
