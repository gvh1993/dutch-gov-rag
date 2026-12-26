using DutchGovRag.Api.Features.Answers.AnswerQuestion;
using DutchGovRag.Api.Features.Documents.ImportDocument;
using DutchGovRag.Api.Features.Laws.ImportLaw;
using DutchGovRag.Api.Features.Laws.RefreshLaws;
using DutchGovRag.Api.Features.Mail.ReadMail;
using DutchGovRag.Api.Features.Search.SearchLaws;
using DutchGovRag.Api.Mcp;
using DutchGovRag.Api.Security;
using DutchGovRag.Application;
using DutchGovRag.Infrastructure;
using DutchGovRag.ServiceDefaults.Health;
using DutchGovRag.ServiceDefaults.Telemetry;

var builder = WebApplication.CreateBuilder(args);

builder.AddTelemetry();
builder.AddSecurity();
builder.AddRateLimits();
builder.AddMcp();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

if (builder.Environment.IsDevelopment())
{
    // Just like importing. It starts after the migrations below, because hosted services start with the application.
    builder.AddLawRefresh();
}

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
app.MapReadMail();
app.MapMcpEndpoint();

if (app.Environment.IsDevelopment())
{
    // Importing is expensive and changes data. It needs its own roles, and stays limited to Development for now.
    app.MapImportLaw();
    app.MapImportDocument();

    await app.Services.MigrateDatabaseAsync();
}

await app.RunAsync();

/// <summary>Entry point; public so integration tests can use <c>WebApplicationFactory&lt;Program&gt;</c>.</summary>
public partial class Program;
