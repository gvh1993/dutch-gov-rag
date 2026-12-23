using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using Microsoft.Extensions.DependencyInjection;

namespace DutchGovRag.Application;

/// <summary>Registers the use cases.</summary>
public static class ApplicationServiceCollection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) =>
        services
            .AddSingleton(TimeProvider.System)
            .AddTransient<ChunkIndexer>()
            .AddTransient<ImportLawHandler>()
            .AddTransient<ImportDocumentHandler>()
            .AddTransient<SearchLawsHandler>()
            .AddTransient<AnswerQuestionHandler>();
}
