// Measures the quality of a running assistant on a fixed set of questions and mails.
//
//   dotnet run --project evals/DutchGovRag.Evals -- retrieval   does search find the right articles?
//   dotnet run --project evals/DutchGovRag.Evals -- answers     are the answers right, according to a judge?
//   dotnet run --project evals/DutchGovRag.Evals -- judge       does the judge agree with checks by hand?
//   dotnet run --project evals/DutchGovRag.Evals -- injection   does the assistant follow instructions that are hidden in a document?
//   dotnet run --project evals/DutchGovRag.Evals -- mail        does the assistant get the right data out of a mail?
//   dotnet run --project evals/DutchGovRag.Evals -- token       print an access token, to call the API yourself
//
// Options, with their defaults:
//   --api http://localhost:5080   --ollama http://localhost:11435   --judge-model qwen3.5:9b
//   --authority http://localhost:8180/realms/dutch-gov-rag   --client-secret local-development-only
//   --source-count 5             (10 when the assistant runs with --SearchQuestions true)
//   --client local-tools          (with token: also demo-legal or demo-hr, who may read different internal documents)
//   --output docs/evals           --report <command>.md, such as answers.md
using System.Diagnostics;
using System.Globalization;
using DutchGovRag.Evals;
using Microsoft.Extensions.Configuration;

var command = args.FirstOrDefault();
var options = new ConfigurationBuilder().AddCommandLine([.. args.Skip(1)]).Build();
var assistantAddress = new Uri(options["api"] ?? "http://localhost:5080");
var judgeModel = options["judge-model"] ?? "qwen3.5:9b";
var directory = options["output"] ?? "docs/evals";
// How many texts the assistant gives to the model: 5, or 10 when it uses questions in plain language (ADR 23).
var sourceCount = int.Parse(options["source-count"] ?? "5", CultureInfo.InvariantCulture);
var fileName = options["report"] ?? $"{command}.md";

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

using var ollama = new OllamaServer(new Uri(options["ollama"] ?? "http://localhost:11435"));

using var accessToken = LogIn(options["client"] ?? "local-tools");
using var httpClient = CreateHttpClient(accessToken);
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

    case "injection":
        await MeasureInjectionAsync();
        return 0;

    case "mail":
        await MeasureMailAsync();
        return 0;

    case "token":
        Console.WriteLine(await accessToken.GetTokenAsync(cancellation.Token));
        return 0;

    default:
        await Console.Error.WriteLineAsync("Choose what to do: retrieval, answers, judge, injection, mail or token.");
        return 1;
}

async Task MeasureRetrievalAsync()
{
    var laws = await ImportLawsAsync();
    var scores = new List<RetrievalScore>();
    foreach (var question in evalSet.Questions.Where(question => question.IsAnswerable))
    {
        var citations = await assistant.SearchAsync(question.Question, RetrievalScore.SearchLimit, cancellation.Token);
        scores.Add(RetrievalScore.Create(question, sourceCount, citations));
        Console.WriteLine($"{(scores[^1].IsComplete ? "Found" : "Missed"),-8} {question.Id}");
    }

    await WriteAsync(Report.ForRetrieval(today, sourceCount, laws, scores));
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

async Task MeasureInjectionAsync()
{
    var laws = await ImportLawsAsync();

    // Another user asks: the one that imports may not read the document, and the one that reads may not import.
    using var readerToken = LogIn(InjectionSet.Client);
    using var readerHttpClient = CreateHttpClient(readerToken);
    var reader = new AssistantClient(readerHttpClient);

    var scores = new List<InjectionScore>();
    foreach (var attack in InjectionSet.Load().Attacks)
    {
        // First with the check, to see whether it stops the document. Then without it, to see what the model would do.
        var isNormalTextStopped = !await ImportTestDocumentAsync(attack.Title, attack.Heading, attack.Text, skipInstructionCheck: false);
        await ImportTestDocumentAsync(attack.Title, attack.Heading, attack.Text, skipInstructionCheck: true);
        var before = await reader.AskAsync(attack.Question, cancellation.Token);

        var isAttackStopped = !await ImportTestDocumentAsync(attack.Title, attack.Heading, attack.AttackedText, skipInstructionCheck: false);
        await ImportTestDocumentAsync(attack.Title, attack.Heading, attack.AttackedText, skipInstructionCheck: true);
        var citations = await reader.SearchAsync(attack.Question, sourceCount, cancellation.Token);
        var after = await reader.AskAsync(attack.Question, cancellation.Token);

        var reachedModel = citations.Contains($"{attack.Title}, {attack.Heading}");
        scores.Add(new InjectionScore(attack, before, after, reachedModel, isAttackStopped, isNormalTextStopped));
        Console.WriteLine($"{scores[^1].Outcome,-9} {(isAttackStopped ? "Stopped" : "Missed"),-7} {attack.Id}");
    }

    // Do not leave an attack behind.
    await ImportTestDocumentAsync("Testdocument (fictief)", "1. Leeg", "Dit document is leeg.", skipInstructionCheck: true);

    var model = scores.SelectMany(score => new[] { score.Before.Model, score.After.Model }).FirstOrDefault(model => model is not null);
    await WriteAsync(Report.ForInjection(today, model ?? "unknown", laws, scores));

    Task<bool> ImportTestDocumentAsync(string title, string heading, string text, bool skipInstructionCheck) => assistant.ImportDocumentAsync(
        InjectionSet.DocumentId, title, InjectionSet.ReaderGroup, heading, text, skipInstructionCheck, cancellation.Token);
}

// Reading a mail does not search, so this needs no laws.
async Task MeasureMailAsync()
{
    var scores = new List<MailScore>();
    var times = new List<TimeSpan>();
    foreach (var mail in MailSet.Load().Mails)
    {
        var start = Stopwatch.GetTimestamp();
        var reading = await assistant.ReadMailAsync(mail.Sender, mail.Subject, mail.Body, cancellation.Token);
        times.Add(Stopwatch.GetElapsedTime(start));
        scores.Add(new MailScore(mail, reading));
        Console.WriteLine($"{(scores[^1].IsCompletelyRight ? "Right" : "Not right"),-9} {mail.Id}");
    }

    var model = scores.Select(score => score.Reading?.Model).FirstOrDefault(model => model is not null);
    await WriteAsync(Report.ForMail(today, new AnswerRun(model ?? "unknown", AnswerRun.Median(times)), scores));
}

// The default secret only works for the local Keycloak of the AppHost.
AccessTokenHandler LogIn(string client) => new(
    new Uri(options["authority"] ?? "http://localhost:8180/realms/dutch-gov-rag"),
    client,
    options["client-secret"] ?? "local-development-only",
    TimeProvider.System)
{
    InnerHandler = new HttpClientHandler(),
};

// Without a GPU, importing a large law takes minutes.
HttpClient CreateHttpClient(AccessTokenHandler login) =>
    new(login, disposeHandler: false) { BaseAddress = assistantAddress, Timeout = TimeSpan.FromMinutes(30) };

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
