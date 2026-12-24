using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace DutchGovRag.Api.Security;

internal static class SecurityExtensions
{
    private const string AuthoritySetting = "Authentication:Schemes:Bearer:Authority";

    /// <summary>
    /// Requires a valid access token for every endpoint that does not explicitly allow anonymous requests, so a new
    /// endpoint is never open by accident. Any OpenID Connect provider works: the address and audience are settings.
    /// </summary>
    public static void AddSecurity(this WebApplicationBuilder builder)
    {
        if (string.IsNullOrWhiteSpace(builder.Configuration[AuthoritySetting]))
        {
            throw new InvalidOperationException($"Setting '{AuthoritySetting}' is missing: the address of the OpenID Connect provider.");
        }

        // Reads the settings under Authentication:Schemes:Bearer.
        // The default is named, because ASP.NET Core stops choosing it when there is a second scheme (MCP).
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        builder.Services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            // Keep the names of the claims as they are in the token.
            options.MapInboundClaims = false;
            options.TokenValidationParameters.RoleClaimType = "roles";
        });

        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }
}
