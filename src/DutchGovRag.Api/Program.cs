using DutchGovRag.Api.Features.Answers.AnswerQuestion;
using DutchGovRag.Api.Features.Documents.ImportDocument;
using DutchGovRag.Api.Features.Laws.ImportLaw;
using DutchGovRag.Api.Features.Search.SearchLaws;
using DutchGovRag.Api.Health;
using DutchGovRag.Api.Security;
using DutchGovRag.Api.Telemetry;
using DutchGovRag.Application;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddTelemetry();
builder.AddSecurity();
builder.AddRateLimits();

builder.Services.AddApplication(builder.Configuration.GetSection("Import").Get<ImportOptions>() ?? new ImportOptions());
builder.Services.AddInfrastructure(builder.Configuration);

// RFC 9457 problem details for every error.
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
// After the login, because the limits are per user.
app.UseRateLimiter();

app.MapHealthEndpoints();
app.MapSearchLaws();
app.MapAnswerQuestion();

if (app.Environment.IsDevelopment())
{
    // Importing is expensive and changes data. It needs its own roles, and stays limited to Development for now.
    app.MapImportLaw();
    app.MapImportDocument();

    await app.Services.CreateDatabaseSchemaAsync();
}

await app.RunAsync();

/// <summary>Entry point; public so integration tests can use <c>WebApplicationFactory&lt;Program&gt;</c>.</summary>
public partial class Program;
