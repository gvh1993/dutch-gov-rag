using DutchGovRag.Web.Assistant;
using DutchGovRag.Web.Components;
using DutchGovRag.Web.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddLogin();
builder.AddAssistant();

// Only static server-side rendering: the browser gets HTML, and there is no connection to keep open.
builder.Services.AddRazorComponents();

var app = builder.Build();

app.UseExceptionHandler("/error", createScopeForErrors: true);
app.UseContentSecurityPolicy();
app.UseAuthentication();
app.UseAuthorization();
app.UseAccessToken();

app.MapGet("/health/live", () => TypedResults.Ok()).AllowAnonymous();
app.MapStaticAssets().AllowAnonymous();
app.MapLogin();
// ASP.NET Core refuses forms that are posted from another site, for all Razor components.
app.MapRazorComponents<App>();

await app.RunAsync();
