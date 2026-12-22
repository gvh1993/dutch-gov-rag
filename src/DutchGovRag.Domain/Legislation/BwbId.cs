using System.Text.RegularExpressions;

namespace DutchGovRag.Domain.Legislation;

/// <summary>
/// Identifies a regulation in the Basiswettenbestand (BWB), the national database behind wetten.overheid.nl.
/// Example: <c>BWBR0005537</c>, the General Administrative Law Act (Algemene wet bestuursrecht).
/// </summary>
public sealed partial record BwbId
{
    public BwbId(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException($"'{value}' is not a BWB id, such as BWBR0005537.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public static bool IsValid(string value) => Format().IsMatch(value);

    public override string ToString() => Value;

    // The id ends up in a URL, so only accept the exact format. \z because $ also matches before a final newline.
    [GeneratedRegex(@"^BWB[RVW][0-9]{7}\z")]
    private static partial Regex Format();
}
