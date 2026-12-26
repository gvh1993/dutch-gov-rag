using DutchGovRag.Application;
using DutchGovRag.Infrastructure;
using DutchGovRag.ServiceDefaults.Health;
using DutchGovRag.ServiceDefaults.Telemetry;
using DutchGovRag.Web.BackgroundJobs;
using DutchGovRag.Web.Components;
using DutchGovRag.Web.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddTelemetry();
builder.AddLogin();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<DeleteOldWooRequestsService>();

// Only static server-side rendering: the browser gets HTML, and there is no connection to keep open.
builder.Services.AddRazorComponents();

var app = builder.Build();

app.UseExceptionHandler("/error", createScopeForErrors: true);
app.UseContentSecurityPolicy();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapStaticAssets().AllowAnonymous();
app.MapLogin();
// ASP.NET Core refuses forms that are posted from another site, for all Razor components.
app.MapRazorComponents<App>();

await app.RunAsync();
