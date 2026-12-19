using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;
using Pulse.Common;

namespace Pulse.Auth;

public static class Auth0Claims
{
    private const string UnavailableCode = "SIGN_IN_UNAVAILABLE";
    private const string UnavailableMessage = "Sign-in is not available right now. Try again later.";

    public static ClaimsPrincipal CreatePrincipal(string accessToken)
    {
        JwtSecurityToken token;

        try
        {
            token = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);
        }
        catch (Exception ex) when (ex is ArgumentException or SecurityTokenException)
        {
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }

        var identity = new ClaimsIdentity(token.Claims, "Auth0", "user_name", "roles");
        Map(identity);
        return new ClaimsPrincipal(identity);
    }

    public static void Map(ClaimsIdentity identity)
    {
        CopyClaim(identity, "https://pulse.app/pulse_user_id", "pulse_user_id");
        CopyClaim(identity, "https://pulse.app/hospital_id", "hospital_id");
        CopyClaim(identity, "https://pulse.app/user_name", "user_name");

        foreach (var claim in identity.FindAll("https://pulse.app/roles").ToArray())
        {
            if (claim.Value.StartsWith("[", StringComparison.Ordinal))
            {
                try
                {
                    using var document = JsonDocument.Parse(claim.Value);

                    if (document.RootElement.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in document.RootElement.EnumerateArray())
                        {
                            AddRole(identity, item.GetString());
                        }

                        continue;
                    }
                }
                catch (JsonException)
                {
                }
            }

            AddRole(identity, claim.Value);
        }
    }

    private static void CopyClaim(ClaimsIdentity identity, string sourceType, string targetType)
    {
        var value = identity.FindFirst(sourceType)?.Value;

        if (!string.IsNullOrWhiteSpace(value) && !identity.HasClaim(targetType, value))
        {
            identity.AddClaim(new Claim(targetType, value));
        }
    }

    private static void AddRole(ClaimsIdentity identity, string? role)
    {
        if (!string.IsNullOrWhiteSpace(role) && !identity.HasClaim("roles", role))
        {
            identity.AddClaim(new Claim("roles", role));
        }
    }
}
