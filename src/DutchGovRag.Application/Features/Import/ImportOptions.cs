namespace DutchGovRag.Application.Features.Import;

/// <summary>Settings of the import, from the configuration section "Import".</summary>
public sealed record ImportOptions
{
    /// <summary>
    /// Lets the chat model write a few questions for every chunk, and searches in those as well. Off by default: it
    /// takes hours on a CPU, and it is not measured yet.
    /// </summary>
    public bool WriteQuestions { get; init; }
}
