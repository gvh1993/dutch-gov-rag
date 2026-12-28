namespace DutchGovRag.Api.Features.SearchQuestions.WriteSearchQuestions;

internal static class SearchQuestionExtensions
{
    /// <summary>Writes questions for the imported texts in the background, when that is turned on.</summary>
    public static void AddSearchQuestions(this WebApplicationBuilder builder)
    {
        builder.Services.AddOptions<SearchQuestionOptions>().BindConfiguration("SearchQuestions").ValidateDataAnnotations().ValidateOnStart();
        builder.Services.AddHostedService<SearchQuestionService>();
    }
}
