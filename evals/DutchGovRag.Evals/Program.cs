// Measures the quality of a running assistant on a fixed set of questions.
//
//   dotnet run --project evals/DutchGovRag.Evals -- retrieval   does search find the right articles?
//   dotnet run --project evals/DutchGovRag.Evals -- answers     are the answers right, according to a judge?
//   dotnet run --project evals/DutchGovRag.Evals -- judge       does the judge agree with checks by hand?
//   dotnet run --project evals/DutchGovRag.Evals -- token       print an access token, to call the API yourself
//
// Options, with their defaults:
//   --api http://localhost:5080   --ollama http://localhost:11435   --judge-model qwen3.5:9b
//   --authority http://localhost:8180/realms/dutch-gov-rag   --client-secret local-development-only
//   --client local-tools          (with token: also demo-legal or demo-hr, who may read different internal documents)
//   --output docs/evals           --report <command>.md, such as answers.md
using System.Diagnostics;
using DutchGovRag.Evals;
using Microsoft.Extensions.Configuration;

var command = args.FirstOrDefault();
var options = new ConfigurationBuilder().AddCommandLine([.. args.Skip(1)]).Build();
var assistantAddress = new Uri(options["api"] ?? "http://localhost:5080");
var judgeModel = options["judge-model"] ?? "qwen3.5:9b";
var directory = options["output"] ?? "docs/evals";
var fileName = options["report"] ?? $"{command}.md";

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

using var ollama = new OllamaServer(new Uri(options["ollama"] ?? "http://localhost:11435"));

// The default secret only works for the local Keycloak of the AppHost.
using var accessToken = new AccessTokenHandler(
    new Uri(options["authority"] ?? "http://localhost:8180/realms/dutch-gov-rag"),
    options["client"] ?? "local-tools",
    options["client-secret"] ?? "local-development-only",
    TimeProvider.System)
{
    InnerHandler = new HttpClientHandler(),
};

// Without a GPU, importing a large law takes minutes; with generated questions, hours.
using var httpClient = new HttpClient(accessToken) { BaseAddress = assistantAddress, Timeout = TimeSpan.FromHours(4) };
var assistant = new AssistantClient(httpClient);
var evalSet = EvalSet.Load();
var today = DateOnly.FromDateTime(DateTime.Now);

switch (command)
{
    case "retrieval":
        await MeasureRetrievalAsync();
        return 0;

    case "answers":
        await MeasureAnswersAsync();
        return 0;

    case "judge":
        await MeasureJudgeAsync();
        return 0;

    case "token":
        Console.WriteLine(await accessToken.GetTokenAsync(cancellation.Token));
        return 0;

    default:
        await Console.Error.WriteLineAsync("Choose what to do: retrieval, answers, judge or token.");
        return 1;
}

async Task MeasureRetrievalAsync()
{
    var laws = await ImportLawsAsync();
    var scores = new List<RetrievalScore>();
    foreach (var question in evalSet.Questions.Where(question => question.IsAnswerable))
    {
        var citations = await assistant.SearchAsync(question.Question, RetrievalScore.SearchLimit, cancellation.Token);
        scores.Add(RetrievalScore.Create(question, citations));
        Console.WriteLine($"{(scores[^1].IsComplete ? "Found" : "Missed"),-8} {question.Id}");
    }

    await WriteAsync(Report.ForRetrieval(today, laws, scores));
}

async Task MeasureAnswersAsync()
{
    var laws = await ImportLawsAsync();

    // All answers first, then all verdicts: a computer without much memory can only hold one of the two models.
    var answers = new List<(EvalQuestion Question, AssistantAnswer Answer)>();
    var times = new List<TimeSpan>();
    foreach (var question in evalSet.Questions)
    {
        Console.WriteLine($"Asking   {question.Id}");
        var start = Stopwatch.GetTimestamp();
        answers.Add((question, await assistant.AskAsync(question.Question, cancellation.Token)));
        times.Add(Stopwatch.GetElapsedTime(start));
    }

    var run = new AnswerRun(
        answers.Select(answer => answer.Answer.Model).FirstOrDefault(model => model is not null) ?? "unknown",
        AnswerRun.Median(times));

    using var chatClient = await ollama.CreateJudgeAsync(judgeModel, cancellation.Token);
    var judge = new AnswerJudge(chatClient);
    var scores = new List<AnswerScore>();
    foreach (var (question, answer) in answers)
    {
        var verdict = AnswerScore.NeedsJudge(question, answer)
            ? await judge.JudgeAsync(question, answer.Answer, cancellation.Token)
            : null;
        scores.Add(new AnswerScore(question, answer, verdict));
        Console.WriteLine($"{scores[^1].Grade,-8} {question.Id}");
    }

    await WriteAsync(Report.ForAnswers(today, run, judgeModel, laws, scores));
}

async Task MeasureJudgeAsync()
{
    using var chatClient = await ollama.CreateJudgeAsync(judgeModel, cancellation.Token);
    var judge = new AnswerJudge(chatClient);
    var scores = new List<CalibrationScore>();
    foreach (var example in JudgeCalibration.Load())
    {
        var question = evalSet.Questions.Single(question => question.Id == example.Id);
        scores.Add(new CalibrationScore(
            question, example.Present, await judge.JudgeAsync(question, example.Answer, cancellation.Token)));
        Console.WriteLine($"{scores[^1].Verdict.Grade,-8} {question.Id} (by hand: {scores[^1].ExpectedGrade})");
    }

    await WriteAsync(Report.ForJudge(today, judgeModel, scores));
}

// Always import: the report must name the version of the law that was used.
async Task<IReadOnlyList<ImportedLaw>> ImportLawsAsync()
{
    var laws = new List<ImportedLaw>();
    foreach (var id in evalSet.Laws)
    {
        Console.WriteLine($"Importing {id}...");
        laws.Add(await assistant.ImportAsync(id, cancellation.Token));
    }

    return laws;
}

async Task WriteAsync(string report)
{
    Directory.CreateDirectory(directory);
    var file = Path.Combine(directory, fileName);
    await File.WriteAllTextAsync(file, report, cancellation.Token);
    Console.WriteLine($"Report: {file}");
}
