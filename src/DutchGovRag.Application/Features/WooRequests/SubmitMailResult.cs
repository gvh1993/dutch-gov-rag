namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>What happened to a mail. Only <see cref="Submitted"/> stores something.</summary>
public abstract record SubmitMailResult
{
    private SubmitMailResult()
    {
    }

    /// <param name="Id">The request that an employee can review now.</param>
    public sealed record Submitted(Guid Id) : SubmitMailResult;

    /// <summary>The model does not see a request in this mail. It can be wrong, so the employee can still submit it without the model.</summary>
    public sealed record OtherMail : SubmitMailResult;

    /// <summary>The mail does not fit in the language model.</summary>
    public sealed record TooLong : SubmitMailResult;

    /// <summary>The mail seems to have an instruction for the AI in it. The employee can submit it without the model.</summary>
    public sealed record HiddenInstruction : SubmitMailResult;

    /// <summary>The model is still busy with something else for this employee.</summary>
    public sealed record Busy : SubmitMailResult;

    /// <summary>The reply of the model does not have the form that was asked for.</summary>
    public sealed record Failed : SubmitMailResult;
}
