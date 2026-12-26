namespace DutchGovRag.Domain.WooRequests;

/// <summary>Who did something with a request. A person who is logged in, never a model.</summary>
public sealed record Employee
{
    public Employee(string id, string name)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("An employee needs an id and a name. Otherwise the log does not say who decided.");
        }

        Id = id;
        Name = name;
    }

    /// <summary>The id at the login server.</summary>
    public string Id { get; }

    /// <summary>The name at that moment. The account can be gone when someone reads the log.</summary>
    public string Name { get; }

    /// <summary>Not the name, so it does not end up in a log file by accident (ADR 8).</summary>
    public override string ToString() => Id;
}
