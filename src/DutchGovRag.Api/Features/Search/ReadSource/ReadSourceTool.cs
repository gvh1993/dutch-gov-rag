using System.ComponentModel;
using System.Security.Claims;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.ServiceDefaults.Security;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace DutchGovRag.Api.Features.Search.ReadSource;

/// <summary>
/// The MCP tool <c>read_source</c>: gets a whole article or section. Search returns pieces, and the exception to a rule
/// can be in the next piece.
/// </summary>
internal sealed class ReadSourceTool(ReadSourceHandler handler)
{
    [McpServerTool(
        Name = "read_source", Title = "Lees een artikel of onderdeel van een document",
        ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("""
        Gets the complete text of one article of a law, or one section of an internal document, with its link.
        Use it after search_sources, which can return only a part. More than one result means that different documents
        have the same citation: do not combine them.
        """)]
    public async Task<SourcesResult> ReadAsync(
        ClaimsPrincipal user,
        [Description("The citation, exactly as search_sources returns it, for example: Wet open overheid, Artikel 4.4")] string citation,
        CancellationToken cancellationToken)
    {
        var chunks = await handler.HandleAsync(citation, user.ToReader(), cancellationToken);

        // The same answer for a source that does not exist and one that the user may not read, so it does not give away which.
        return chunks.Count > 0
            ? SourcesResult.Combine(chunks)
            : throw new McpException("No source with this citation. Use a citation exactly as search_sources returns it.");
    }
}
