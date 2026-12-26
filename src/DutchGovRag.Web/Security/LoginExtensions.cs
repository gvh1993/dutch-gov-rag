using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DutchGovRag.Web.Security;

internal static class LoginExtensions
{
    /// <summary>
    /// How long the groups and roles of a login are used. After that the provider is asked again, also when the user is active;
    /// that needs no password while the session at the provider lasts. So a user who leaves a group, or whose account is
    /// blocked, can read its documents for at most this long. The same holds for the pages of a role.
    /// </summary>
    private static readonly TimeSpan SessionLength = TimeSpan.FromHours(1);

    /// <summary>
    /// Logs users in with an OpenID Connect provider. Who they are, their groups and their roles are in an encrypted cookie that scripts
    /// in the browser cannot read. Every page needs a login unless it says otherwise.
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
            .AddCookie(options =>
            {
                options.Cookie.Name = "assistant";
                options.ExpireTimeSpan = SessionLength;
                options.SlidingExpiration = false;
                options.AccessDeniedPath = "/access-denied";
            })
            .AddOpenIdConnect(options =>
            {
                options.Authority = Required("Authority");
                // Only needed when this application reaches the provider at another address than the browser does.
                options.MetadataAddress = settings["MetadataAddress"];
                options.ClientId = Required("ClientId");
                options.ClientSecret = Required("ClientSecret");
                options.RequireHttpsMetadata = settings.GetValue("RequireHttpsMetadata", defaultValue: true);

                options.ResponseType = OpenIdConnectResponseType.Code;
                // The answer of the provider is a normal link back, so cookies that stay within this site are enough.
                options.ResponseMode = OpenIdConnectResponseMode.Query;
                options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                options.NonceCookie.SameSite = SameSiteMode.Lax;

                // Keep the names of the claims as they are in the token.
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "name";
                options.TokenValidationParameters.RoleClaimType = "roles";
                options.Events.OnTokenValidated = KeepIdToken;
                options.Events.OnRedirectToIdentityProviderForSignOut = NameThisApplication;
                options.Events.OnRedirectToIdentityProvider = ExplainWhenFormCannotContinue;
            });

        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddCascadingAuthenticationState();

        string Required(string name) => settings[name] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Setting 'Login:{name}' is missing.");
    }

    /// <summary>
    /// The provider needs this token to log out without a question. The access token is not kept: nothing here uses it.
    /// </summary>
    private static Task KeepIdToken(TokenValidatedContext context)
    {
        context.Properties!.StoreTokens(
            [new AuthenticationToken { Name = OpenIdConnectParameterNames.IdToken, Value = context.TokenEndpointResponse!.IdToken }]);

        return Task.CompletedTask;
    }

    /// <summary>Without an id token, the provider needs to know which application asks. It then asks the user to confirm.</summary>
    private static Task NameThisApplication(RedirectContext context)
    {
        context.ProtocolMessage.ClientId = context.Options.ClientId;

        return Task.CompletedTask;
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

    public static void MapLogin(this IEndpointRouteBuilder routes)
    {
        // Also for a user who still has a cookie, but whose session at the provider has ended.
        routes.MapGet("/login", () => TypedResults.Challenge(
            new AuthenticationProperties { RedirectUri = "/" }, [OpenIdConnectDefaults.AuthenticationScheme])).AllowAnonymous();

        // Ends the session here and at the provider. Otherwise the next login would not ask for a password. Also for a
        // user whose cookie has expired, because the session at the provider can still exist.
        routes.MapPost("/logout", () => TypedResults.SignOut(
            new AuthenticationProperties { RedirectUri = "/" },
            [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme])).AllowAnonymous();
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
