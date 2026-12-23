using System.Text.RegularExpressions;

namespace DutchGovRag.Domain.Documents;

/// <summary>
/// Identifies an internal document, for example <c>werkinstructie-bezwaar</c>. Only lowercase letters, digits and
/// hyphens, so it can never be the id of a law (<see cref="Legislation.BwbId"/>) and replace that law.
/// </summary>
public sealed partial record DocumentId
{
    private const int MaxLength = 100;

    public DocumentId(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException($"'{value}' is not a document id, such as werkinstructie-bezwaar.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public static bool IsValid(string value) => value.Length <= MaxLength && Format().IsMatch(value);

    public override string ToString() => Value;

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*\z")]
    private static partial Regex Format();
}
