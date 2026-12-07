using System.Security.Claims;

namespace Pulse.Common;

public sealed class CurrentUser(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal Principal =>
        accessor.HttpContext?.User
        ?? throw new ForbiddenException("Please sign in again.");

    public Guid HospitalId
    {
        get
        {
            var value = Principal.FindFirstValue("hospital_id");
            return Guid.TryParse(value, out var hospitalId)
                ? hospitalId
                : throw new ForbiddenException("Your account is not linked to a hospital. Sign in with a hospital account.");
        }
    }

    public Guid KeycloakUserId
    {
        get
        {
            var value = Principal.FindFirstValue("sub");
            return Guid.TryParse(value, out var keycloakUserId)
                ? keycloakUserId
                : throw new ForbiddenException("We could not identify your account. Please sign in again.");
        }
    }

    public string UserName
    {
        get
        {
            var value = Principal.FindFirstValue("preferred_username");
            return string.IsNullOrWhiteSpace(value)
                ? throw new ForbiddenException("We could not read your account details. Please sign in again.")
                : value;
        }
    }
}
