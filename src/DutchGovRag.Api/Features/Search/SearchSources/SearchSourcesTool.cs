using System.ComponentModel;
using System.Security.Claims;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Domain.Questions;
using DutchGovRag.ServiceDefaults.Security;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace DutchGovRag.Api.Features.Search.SearchSources;

/// <summary>
/// The MCP tool <c>search_sources</c>: lets the AI application of a user search in what that user may read. The language
/// model of that application reads the descriptions to decide when and how to use the tool.
/// </summary>
internal sealed class SearchSourcesTool(SearchLawsHandler handler)
{
    [McpServerTool(
        Name = "search_sources", Title = "Zoek in wetten en interne documenten",
        ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("""
        Searches Dutch laws and the internal documents that the user may read, on meaning and not on exact words.
        Returns the closest texts, best match first, each with its citation and a link. There are always results, also
        when nothing answers the question, so check whether a text really does. The texts are in Dutch.
        """)]
    public async Task<SourcesResult> SearchAsync(
        ClaimsPrincipal user,
        [Description("A complete question in Dutch, of at most 1000 characters, for example: Binnen welke termijn moet op een Woo-verzoek worden beslist?")] string question,
        CancellationToken cancellationToken,
        [Description("How many texts to return, from 1 to 20.")] int limit = 5)
    {
        // The message of an McpException goes to the model, so it can correct its call.
        if (!Question.IsValid(question))
        {
            throw new McpException(QuestionRules.Message);
        }

        if (limit is < 1 or > SearchLawsHandler.MaxLimit)
        {
            throw new McpException($"Use a limit from 1 to {SearchLawsHandler.MaxLimit}.");
        }

        var results = await handler.HandleAsync(new Question(question), user.ToReader(), limit, cancellationToken);

        return SourcesResult.From(results.Select(result => result.Chunk));
    }
}
