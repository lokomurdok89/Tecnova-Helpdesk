using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.ComponentModel;

namespace Helpdesk.Infrastructure.Configuration;

public sealed class JwtSettings
{
    public const string SigningAlgorithm = SecurityAlgorithms.HmacSha256;
    public SymmetricSecurityKey SigningKey { get; }
    public string Issuer { get; }
    public string Audience { get; }
    internal int LifetimeMinutes { get; }

    private JwtSettings(SymmetricSecurityKey signingKey, string issuer, string audience, int lifetimeMinutes)
    {
        SigningKey = signingKey;
        Issuer = issuer;
        Audience = audience;
        LifetimeMinutes = lifetimeMinutes;
    }

    internal static JwtSettings Read(IConfiguration configuration)
    {
        var jwt = configuration.GetSection("Jwt");
        var encodedKey = jwt["SigningKey"];
        byte[]? key = null;
        if (!string.IsNullOrWhiteSpace(encodedKey))
        {
            try
            {
                key = Convert.FromBase64String(encodedKey);
            }
            catch (FormatException)
            {
                // Report the configuration key, not its value or the decoder's exception.
            }
        }

        if (key is not { Length: >= 32 })
        {
            throw new InvalidOperationException("Configure Jwt:SigningKey with at least 32 random bytes encoded as Base64.");
        }

        var lifetime = ReadLifetimeMinutes(jwt["LifetimeMinutes"]);
        var issuer = jwt["Issuer"] ?? "Helpdesk.Api";
        var audience = jwt["Audience"] ?? "Helpdesk.Client";
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience must not be empty.");
        }

        return new JwtSettings(new SymmetricSecurityKey(key), issuer, audience, lifetime);
    }

    private static int ReadLifetimeMinutes(string? value)
    {
        if (value is null)
        {
            return 30;
        }

        try
        {
            // Match the configuration binder's invariant integer conversion without depending on it.
            if (new Int32Converter().ConvertFromInvariantString(value) is int lifetime && lifetime > 0)
            {
                return lifetime;
            }
        }
        catch (ArgumentException)
        {
            // Report the setting name without echoing the supplied value.
        }

        throw new InvalidOperationException("Jwt:LifetimeMinutes must be a positive integer.");
    }
}
