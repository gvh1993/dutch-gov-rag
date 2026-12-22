// Measures the quality of a running assistant on a fixed set of questions.
// Usage: dotnet run --project evals/DutchGovRag.Evals -- [address of the API] [directory for the report]
using DutchGovRag.Evals;

var address = new Uri(args.ElementAtOrDefault(0) ?? "http://localhost:5080");
var directory = args.ElementAtOrDefault(1) ?? "docs/evals";

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

// Without a GPU, importing a large law takes minutes.
using var httpClient = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromMinutes(30) };
var assistant = new AssistantClient(httpClient);
var evalSet = EvalSet.Load();

// Always import: the report must name the version of the law that was used.
var laws = new List<ImportedLaw>();
foreach (var id in evalSet.Laws)
{
    Console.WriteLine($"Importing {id}...");
    laws.Add(await assistant.ImportAsync(id, cancellation.Token));
}

var retrieval = new List<RetrievalScore>();
foreach (var question in evalSet.Questions.Where(question => question.IsAnswerable))
{
    var citations = await assistant.SearchAsync(question.Question, RetrievalScore.SearchLimit, cancellation.Token);
    var score = RetrievalScore.Create(question, citations);
    retrieval.Add(score);
    Console.WriteLine($"{(score.IsComplete ? "found " : "MISSED")} {question.Id}");
}

Directory.CreateDirectory(directory);
var file = Path.Combine(directory, "retrieval.md");
await File.WriteAllTextAsync(file, RetrievalReport.Create(DateOnly.FromDateTime(DateTime.Now), laws, retrieval), cancellation.Token);
Console.WriteLine($"Report: {file}");
