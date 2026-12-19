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

    public Guid PulseUserId
    {
        get
        {
            var value = Principal.FindFirstValue("pulse_user_id");
            return Guid.TryParse(value, out var pulseUserId)
                ? pulseUserId
                : throw new ForbiddenException("We could not identify your account. Please sign in again.");
        }
    }

    public string UserName
    {
        get
        {
            var value = Principal.FindFirstValue("user_name")
                ?? Principal.FindFirstValue("email");

            return string.IsNullOrWhiteSpace(value)
                ? throw new ForbiddenException("We could not read your account details. Please sign in again.")
                : value;
        }
    }
}
