using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace DutchGovRag.IntegrationTests.Infrastructure;

/// <summary>Creates access tokens like those of the login server, signed with a key that only exists during the tests.</summary>
internal static class TestTokens
{
    public const string Issuer = "https://login.test/realms/dutch-gov-rag";
    public const string Audience = "dutch-gov-rag-api";

    private static readonly RsaSecurityKey Key = CreateKey();

    /// <summary>What the API normally downloads from the login server: its name and public key.</summary>
    public static OpenIdConnectConfiguration Provider { get; } = new() { Issuer = Issuer, SigningKeys = { Key } };

    public static RsaSecurityKey CreateKey() => new(RSA.Create(2048)) { KeyId = Guid.NewGuid().ToString() };

    /// <summary>
    /// A token of a new user every time, because the limits are per user and tests run at the same time. The user has
    /// every role unless the test says otherwise, but no groups.
    /// </summary>
    public static string Create(
        string audience = Audience, string issuer = Issuer, string[]? roles = null, string[]? groups = null, TimeSpan? validFor = null, SecurityKey? key = null)
    {
        var expires = DateTime.UtcNow + (validFor ?? TimeSpan.FromHours(1));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = expires.AddHours(-1),
            NotBefore = expires.AddHours(-1),
            Expires = expires,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = Guid.NewGuid().ToString(),
                ["roles"] = roles ?? ["law-importer", "document-importer"],
                ["groups"] = groups ?? [],
            },
            SigningCredentials = new SigningCredentials(key ?? Key, SecurityAlgorithms.RsaSha256),
        });
    }
}
