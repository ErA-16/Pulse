using System.Security.Claims;

namespace Pulse.Common;

public sealed class CurrentUser(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal Principal =>
        accessor.HttpContext?.User
        ?? throw new ForbiddenException("The request has no authenticated user.");

    public Guid HospitalId
    {
        get
        {
            var value = Principal.FindFirstValue("hospital_id");
            return Guid.TryParse(value, out var hospitalId)
                ? hospitalId
                : throw new ForbiddenException("The access token does not contain a valid hospital id.");
        }
    }

    public Guid KeycloakUserId
    {
        get
        {
            var value = Principal.FindFirstValue("sub");
            return Guid.TryParse(value, out var keycloakUserId)
                ? keycloakUserId
                : throw new ForbiddenException("The access token does not contain a valid user id.");
        }
    }

    public string UserName
    {
        get
        {
            var value = Principal.FindFirstValue("preferred_username");
            return string.IsNullOrWhiteSpace(value)
                ? throw new ForbiddenException("The access token does not contain a user name.")
                : value;
        }
    }
}
