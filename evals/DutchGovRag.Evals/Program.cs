// Measures the quality of a running assistant on a fixed set of questions.
//
//   dotnet run --project evals/DutchGovRag.Evals -- retrieval   does search find the right articles?
//   dotnet run --project evals/DutchGovRag.Evals -- answers     are the answers right, according to a judge?
//   dotnet run --project evals/DutchGovRag.Evals -- judge       does the judge see the same points as a person?
//   dotnet run --project evals/DutchGovRag.Evals -- sources     does the judge see the same unsupported sentences?
//
// Options, with their defaults:
//   --api http://localhost:5080   --ollama http://localhost:11435   --judge-model qwen3.5:9b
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

    case "sources":
        await MeasureSourceJudgeAsync();
        return 0;

    default:
        await Console.Error.WriteLineAsync("Choose what to measure: retrieval, answers, judge or sources.");
        return 1;
}

async Task MeasureRetrievalAsync()
{
    var laws = await ImportLawsAsync();
    var scores = new List<RetrievalScore>();
    foreach (var question in evalSet.Questions.Where(question => question.IsAnswerable))
    {
        var results = await assistant.SearchAsync(question.Question, RetrievalScore.SearchLimit, cancellation.Token);
        scores.Add(RetrievalScore.Create(question, [.. results.Select(result => result.Citation)]));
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
    var sourceJudge = new SourceJudge(chatClient);
    var scores = new List<AnswerScore>();
    foreach (var (question, answer) in answers)
    {
        var verdict = AnswerScore.NeedsJudge(question, answer)
            ? await judge.JudgeAsync(question, answer.Answer, cancellation.Token)
            : null;
        var sentences = answer.Found
            ? await sourceJudge.JudgeAsync(
                question.Question, answer.Answer, await GetSourcesAsync(question, answer), cancellation.Token)
            : [];
        scores.Add(new AnswerScore(question, answer, verdict) { Sentences = sentences });
        Console.WriteLine(
            $"{scores[^1].Grade,-8} {question.Id}: {sentences.Count(sentence => sentence.Supported)} of {sentences.Count} sentences supported");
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

async Task MeasureSourceJudgeAsync()
{
    using var chatClient = await ollama.CreateJudgeAsync(judgeModel, cancellation.Token);
    var judge = new SourceJudge(chatClient);
    var scores = new List<SourceCalibrationScore>();
    foreach (var answer in SourceCalibration.Load())
    {
        var question = evalSet.Questions.Single(question => question.Id == answer.Id);
        foreach (var example in answer.Sentences)
        {
            var check = await judge.JudgeSentenceAsync(
                question.Question, answer.Answer, example.Text, answer.Sources, cancellation.Token);
            scores.Add(new SourceCalibrationScore(question, example, check));
            Console.WriteLine($"{(scores[^1].Agrees ? "Same" : "Differs"),-8} {question.Id}: {example.Text}");
        }
    }

    await WriteAsync(Report.ForSourceJudge(today, judgeModel, scores));
}

// The answer only names its sources. The same search gives their text.
async Task<IReadOnlyDictionary<int, string>> GetSourcesAsync(EvalQuestion question, AssistantAnswer answer)
{
    var results = await assistant.SearchAsync(question.Question, RetrievalScore.SourceCount, cancellation.Token);

    return answer.Sources.ToDictionary(source => source.Number, source => results[source.Number - 1] is var result && result.Citation == source.Citation
        ? result.Text
        : throw new InvalidDataException($"Search does not return source {source.Number} of '{question.Id}'."));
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
