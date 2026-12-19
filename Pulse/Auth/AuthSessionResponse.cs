using System.Security.Claims;

namespace Pulse.Auth;

public sealed record AuthSessionResponse(
    bool Authenticated,
    string[] Roles,
    string? HospitalId,
    string? UserName)
{
    public static AuthSessionResponse From(ClaimsPrincipal principal)
    {
        var roles = principal.FindAll("roles")
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new AuthSessionResponse(
            principal.Identity?.IsAuthenticated == true,
            roles,
            principal.FindFirstValue("hospital_id"),
            principal.FindFirstValue("user_name"));
    }
}
