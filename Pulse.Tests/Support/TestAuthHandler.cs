using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pulse.Common;

namespace Pulse.Tests.Support;

public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Headers.ContainsKey("X-Test-Unauthenticated"))
        {
            return AuthenticateResult.Fail("Unauthenticated");
        }

        if (!Request.Headers.ContainsKey("X-Test-Authenticated"))
        {
            return AuthenticateResult.NoResult();
        }

        var claims = new List<Claim>();

        if (Request.Headers.TryGetValue("X-Test-Sub", out var sub) && !string.IsNullOrWhiteSpace(sub))
        {
            claims.Add(new Claim("sub", sub.ToString()));
        }

        if (Request.Headers.TryGetValue("X-Test-User", out var user) && !string.IsNullOrWhiteSpace(user))
        {
            claims.Add(new Claim("preferred_username", user.ToString()));
        }

        if (Request.Headers.TryGetValue("X-Test-HospitalId", out var hospitalId) && !string.IsNullOrWhiteSpace(hospitalId))
        {
            claims.Add(new Claim("hospital_id", hospitalId.ToString()));
        }

        if (Request.Headers.TryGetValue("X-Test-Roles", out var roles))
        {
            foreach (var role in roles.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                claims.Add(new Claim("roles", role));
            }
        }

        var identity = new ClaimsIdentity(claims, SchemeName, "preferred_username", "roles");
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return AuthenticateResult.Success(ticket);
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.ContentType = "application/json";
        await Response.WriteAsJsonAsync(new ApiError("UNAUTHORIZED", "A valid sign-in token is required."));
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        Response.ContentType = "application/json";
        await Response.WriteAsJsonAsync(new ApiError("FORBIDDEN", "You do not have access to this resource."));
    }
}
