using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Import;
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

        // Every use case is a class whose name ends with Handler, so a new one is registered by itself.
        foreach (var handler in typeof(ApplicationServiceCollection).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.Name.EndsWith("Handler", StringComparison.Ordinal)))
        {
            services.AddTransient(handler);
        }

        return services
            .AddSingleton(TimeProvider.System)
            .AddSingleton(provider => provider.GetRequiredService<IOptions<ImportOptions>>().Value)
            .AddTransient<QuestionWriter>()
            .AddTransient<ChunkIndexer>()
            .AddSingleton<AnswerLimiter>();
    }
}
