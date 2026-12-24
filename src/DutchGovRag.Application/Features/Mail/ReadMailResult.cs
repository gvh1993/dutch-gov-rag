namespace DutchGovRag.Application.Features.Mail;

/// <summary>What came out of reading a mail. Every host decides how to show it.</summary>
public abstract record ReadMailResult
{
    private ReadMailResult()
    {
    }

    public sealed record Read(MailProposal Proposal) : ReadMailResult;

    /// <summary>The model is still busy with something else for this reader.</summary>
    public sealed record Busy : ReadMailResult;

    /// <summary>The reply of the model does not have the form that was asked for.</summary>
    public sealed record Failed : ReadMailResult;
}
