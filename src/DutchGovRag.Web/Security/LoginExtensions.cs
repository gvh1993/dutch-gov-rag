using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DutchGovRag.Web.Security;

internal static class LoginExtensions
{
    /// <summary>
    /// Logs users in with an OpenID Connect provider. The tokens stay on the server side of the application: they are in
    /// an encrypted cookie that scripts in the browser cannot read. Every page needs a login unless it says otherwise.
    /// </summary>
    public static void AddLogin(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("Login");

        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie(options => options.Cookie.Name = "assistant")
            .AddOpenIdConnect(options =>
            {
                options.Authority = Required("Authority");
                options.ClientId = Required("ClientId");
                options.ClientSecret = Required("ClientSecret");
                options.RequireHttpsMetadata = settings.GetValue("RequireHttpsMetadata", defaultValue: true);

                options.ResponseType = OpenIdConnectResponseType.Code;
                // The answer of the provider is a normal link back, so cookies that stay within this site are enough.
                options.ResponseMode = OpenIdConnectResponseMode.Query;
                options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                options.NonceCookie.SameSite = SameSiteMode.Lax;

                options.SaveTokens = true;
                // Keep the names of the claims as they are in the token.
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "name";
                options.Events.OnRedirectToIdentityProvider = ExplainWhenFormCannotContinue;
            });

        // Renews the access token, which is only valid for some minutes.
        builder.Services.AddOpenIdConnectAccessTokenManagement();
        builder.Services.AddScoped<AccessToken>();

        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddCascadingAuthenticationState();

        string Required(string name) => settings[name] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Setting 'Login:{name}' is missing.");
    }

    /// <summary>
    /// A form that is sent after the session has ended cannot continue after a login: the browser comes back with a GET.
    /// The question form is also sent by a script, and that cannot follow a redirect to the login server.
    /// </summary>
    private static Task ExplainWhenFormCannotContinue(RedirectContext context)
    {
        if (!HttpMethods.IsGet(context.Request.Method))
        {
            context.Response.Redirect("/session-expired");
            context.HandleResponse();
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Gets the access token before a page starts, and renews it when needed. The new tokens go into the cookie, which is
    /// no longer possible when the first part of a page has been sent. So this cannot wait until the page calls the API.
    /// </summary>
    public static void UseAccessToken(this WebApplication app) => app.Use(async (context, next) =>
    {
        var isPage = context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>() is not null;
        if (isPage && context.User.Identity?.IsAuthenticated is true)
        {
            var result = await context.GetUserAccessTokenAsync(ct: context.RequestAborted);
            context.RequestServices.GetRequiredService<AccessToken>().Value = result.Succeeded ? result.Token.AccessToken.ToString() : null;
        }

        await next(context);
    });

    public static void MapLogin(this IEndpointRouteBuilder routes)
    {
        // Also for a user who still has a cookie, but whose session at the provider has ended.
        routes.MapGet("/login", () => TypedResults.Challenge(
            new AuthenticationProperties { RedirectUri = "/" }, [OpenIdConnectDefaults.AuthenticationScheme])).AllowAnonymous();

        // Ends the session here and at the provider. Otherwise the next login would not ask for a password.
        routes.MapPost("/logout", () => TypedResults.SignOut(
            new AuthenticationProperties { RedirectUri = "/" },
            [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]));
    }

    /// <summary>
    /// Lets the browser only load styles and scripts of this application. A second line of defence, in case text of the
    /// language model or of a document is ever shown as HTML.
    /// </summary>
    public static void UseContentSecurityPolicy(this WebApplication app)
    {
        // The login server is in here because logging out is a form that ends there.
        var provider = new Uri(app.Configuration["Login:Authority"]!).GetLeftPart(UriPartial.Authority);
        var policy = $"default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self' {provider}";

        app.Use((context, next) =>
        {
            context.Response.Headers.ContentSecurityPolicy = policy;
            return next(context);
        });
    }
}
