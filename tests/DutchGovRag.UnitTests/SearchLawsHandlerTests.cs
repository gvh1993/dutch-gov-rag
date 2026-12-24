using AwesomeAssertions;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Domain.Questions;

namespace DutchGovRag.UnitTests;

public class SearchLawsHandlerTests
{
    /// <summary>The hosts explain the limit to the user. The handler refuses it as well, for a host that forgets to check.</summary>
    [Test]
    [Arguments(0)]
    [Arguments(SearchLawsHandler.MaxLimit + 1)]
    public async Task Search_GivenLimitOutOfRange_ShouldThrow(int limit)
    {
        // Refused before the model or the database is used.
        var handler = new SearchLawsHandler(embeddingGenerator: null!, chunkSearch: null!);

        await FluentActions.Awaiting(() => handler.HandleAsync(new Question("Mag dit?"), new Reader("id", []), limit, CancellationToken.None))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();
    }
}
