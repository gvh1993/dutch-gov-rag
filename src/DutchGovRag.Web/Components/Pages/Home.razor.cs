using System.ComponentModel.DataAnnotations;
using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Domain.Questions;
using DutchGovRag.ServiceDefaults.Security;
using Microsoft.AspNetCore.Components;

namespace DutchGovRag.Web.Components.Pages;

/// <summary>One question and its answer. Uses the same handler as the API, so the same rules apply.</summary>
public sealed partial class Home(AnswerQuestionHandler handler, ILogger<Home> logger)
{
    private bool _waiting;
    private bool _failed;
    private AnswerResult? _result;

    [SupplyParameterFromForm]
    private QuestionForm? Input { get; set; }

    [CascadingParameter]
    private HttpContext HttpContext { get; set; } = null!;

    protected override void OnInitialized() => Input ??= new();

    private async Task AskAsync()
    {
        _waiting = true;
        try
        {
            // Stops the language model when the user closes the page.
            _result = await handler.HandleAsync(new Question(Input!.Question!), HttpContext.User.ToReader(), HttpContext.RequestAborted);
        }
        catch (Exception exception) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            // The first part of the page has been sent, so the error page can no longer take its place.
            LogFailed(exception);
            _failed = true;
        }

        _waiting = false;
    }

    // Never log the question: it can contain personal data (ADR 8).
    [LoggerMessage(LogLevel.Error, "Answering a question failed.")]
    private partial void LogFailed(Exception exception);

    private sealed class QuestionForm
    {
        [Required(ErrorMessage = "Vul een vraag in.")]
        [StringLength(Domain.Questions.Question.MaxLength, ErrorMessage = "Gebruik hoogstens {1} tekens.")]
        public string? Question { get; set; }
    }
}
