using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Application.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DutchGovRag.Application;

/// <summary>Registers the use cases.</summary>
public static class ApplicationServiceCollection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddOptions<ModelLimits>()
            .BindConfiguration("RateLimits")
            .Validate(limits => limits.ModelCallsAtOnce > 0, "RateLimits:ModelCallsAtOnce must be at least 1.")
            .ValidateOnStart();

        services.AddOptions<ImportOptions>().BindConfiguration("Import");

        services.AddOptions<WooRequestRetention>()
            .BindConfiguration("WooRequestRetention")
            .Validate(retention => retention.DaysAfterReview > 0, "WooRequestRetention:DaysAfterReview must be at least 1.")
            .ValidateOnStart();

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
            .AddTransient<LawIndexer>()
            .AddTransient<HiddenInstructionDetector>()
            .AddSingleton<ModelLimiter>();
    }
}
