namespace DutchGovRag.Web.Assistant;

internal static class AssistantExtensions
{
    /// <summary>A bit longer than the five minutes that the API waits for the language model.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(6);

    public static void AddAssistant(this WebApplicationBuilder builder)
    {
        var address = builder.Configuration["Assistant:Address"]
            ?? throw new InvalidOperationException("Setting 'Assistant:Address' is missing: the address of the API.");

        builder.Services.AddHttpClient<AssistantClient>(client =>
        {
            client.BaseAddress = new Uri(address);
            client.Timeout = Timeout;
        });
    }
}
