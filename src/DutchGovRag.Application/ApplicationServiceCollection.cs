using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DutchGovRag.Application;

/// <summary>Registers the use cases.</summary>
public static class ApplicationServiceCollection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddOptions<AnswerLimits>()
            .BindConfiguration("RateLimits")
            .Validate(limits => limits.AnswersAtOnce > 0, "RateLimits:AnswersAtOnce must be at least 1.")
            .ValidateOnStart();

        services.AddOptions<ImportOptions>().BindConfiguration("Import");

        return services
            .AddSingleton(TimeProvider.System)
            .AddSingleton(provider => provider.GetRequiredService<IOptions<ImportOptions>>().Value)
            .AddTransient<QuestionWriter>()
            .AddTransient<ChunkIndexer>()
            .AddTransient<ImportLawHandler>()
            .AddTransient<ImportDocumentHandler>()
            .AddTransient<SearchLawsHandler>()
            .AddSingleton<AnswerLimiter>()
            .AddTransient<AnswerQuestionHandler>();
    }
}
