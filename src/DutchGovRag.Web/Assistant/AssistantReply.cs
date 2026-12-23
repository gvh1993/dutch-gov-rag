namespace DutchGovRag.Web.Assistant;

/// <summary>What came back from the API: an answer, or a problem to explain to the user.</summary>
internal sealed record AssistantReply(AssistantAnswer? Answer, AssistantProblem Problem = AssistantProblem.None);

internal enum AssistantProblem
{
    None,

    /// <summary>The session at the login server has ended.</summary>
    LoginExpired,

    /// <summary>The user reached a limit, usually because the previous answer is not finished.</summary>
    TooManyRequests,

    /// <summary>The API refused the question or does not work.</summary>
    Unavailable,
}
