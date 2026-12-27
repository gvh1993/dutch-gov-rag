using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Application.Features.Mail;

/// <summary>What came out of reading a mail. Every host decides how to show it.</summary>
public abstract record ReadMailResult
{
    private ReadMailResult()
    {
    }

    /// <param name="Proposal">For an employee to check.</param>
    /// <param name="Model">The language model that read the mail, when the provider reports it.</param>
    public sealed record WooRequest(WooRequestProposal Proposal, string? Model) : ReadMailResult;

    /// <summary>Anything that is not read any further yet, such as an objection or a complaint.</summary>
    /// <param name="Model">The language model that read the mail, when the provider reports it.</param>
    public sealed record OtherMail(string? Model) : ReadMailResult;

    /// <summary>The mail does not fit in the language model together with its instructions.</summary>
    public sealed record TooLong : ReadMailResult;

    /// <summary>The mail seems to have an instruction for the AI in it, so a proposal cannot be trusted. An employee has to read it.</summary>
    public sealed record HiddenInstruction : ReadMailResult;

    /// <summary>The model is still busy with something else for this user.</summary>
    public sealed record Busy : ReadMailResult;

    /// <summary>The reply of the model does not have the form that was asked for.</summary>
    public sealed record Failed : ReadMailResult;
}
