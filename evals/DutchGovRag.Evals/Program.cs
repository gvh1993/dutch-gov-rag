// Measures the quality of a running assistant on a fixed set of questions.
//
//   dotnet run --project evals/DutchGovRag.Evals -- retrieval   does search find the right articles?
//   dotnet run --project evals/DutchGovRag.Evals -- answers     are the answers right, according to a judge?
//   dotnet run --project evals/DutchGovRag.Evals -- judge       does the judge agree with checks by hand?
//
// Options, with their defaults:
//   --api http://localhost:5080   --ollama http://localhost:11434   --judge-model qwen3.5:9b   --output docs/evals
using DutchGovRag.Evals;
using Microsoft.Extensions.Configuration;

var command = args.FirstOrDefault();
var options = new ConfigurationBuilder().AddCommandLine([.. args.Skip(1)]).Build();
var assistantAddress = new Uri(options["api"] ?? "http://localhost:5080");
var ollamaAddress = new Uri(options["ollama"] ?? "http://localhost:11434");
var judgeModel = options["judge-model"] ?? "qwen3.5:9b";
var directory = options["output"] ?? "docs/evals";

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

// Without a GPU, importing a large law takes minutes.
using var httpClient = new HttpClient { BaseAddress = assistantAddress, Timeout = TimeSpan.FromMinutes(30) };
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

    default:
        await Console.Error.WriteLineAsync("Choose what to measure: retrieval, answers or judge.");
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

    await WriteAsync("retrieval.md", Report.ForRetrieval(today, laws, scores));
}

async Task MeasureAnswersAsync()
{
    var laws = await ImportLawsAsync();

    // All answers first, then all verdicts: a computer without much memory can only hold one of the two models.
    var answers = new List<(EvalQuestion Question, AssistantAnswer Answer)>();
    foreach (var question in evalSet.Questions)
    {
        Console.WriteLine($"Asking   {question.Id}");
        answers.Add((question, await assistant.AskAsync(question.Question, cancellation.Token)));
    }

    using var chatClient = OllamaJudge.CreateClient(ollamaAddress, judgeModel);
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

    await WriteAsync("answers.md", Report.ForAnswers(today, judgeModel, laws, scores));
}

async Task MeasureJudgeAsync()
{
    using var chatClient = OllamaJudge.CreateClient(ollamaAddress, judgeModel);
    var judge = new AnswerJudge(chatClient);
    var scores = new List<CalibrationScore>();
    foreach (var example in JudgeCalibration.Load())
    {
        var question = evalSet.Questions.Single(question => question.Id == example.Id);
        scores.Add(new CalibrationScore(
            question, example.Present, await judge.JudgeAsync(question, example.Answer, cancellation.Token)));
        Console.WriteLine($"{scores[^1].Verdict.Grade,-8} {question.Id} (by hand: {scores[^1].ExpectedGrade})");
    }

    await WriteAsync("judge.md", Report.ForJudge(today, judgeModel, scores));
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

async Task WriteAsync(string fileName, string report)
{
    Directory.CreateDirectory(directory);
    var file = Path.Combine(directory, fileName);
    await File.WriteAllTextAsync(file, report, cancellation.Token);
    Console.WriteLine($"Report: {file}");
}
