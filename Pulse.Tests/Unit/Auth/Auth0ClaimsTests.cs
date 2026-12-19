using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Pulse.Auth;
using Pulse.Common;

namespace Pulse.Tests.Unit.Auth;

public sealed class Auth0ClaimsTests
{
    [Fact]
    public void CreatePrincipal_MapsNamespacedClaimsAndRoles()
    {
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims:
        [
            new Claim("sub", "auth0|user-1"),
            new Claim("https://pulse.app/pulse_user_id", "7f6d3d2f-4c8a-4f0a-9e7d-2b1c3d4e5f60"),
            new Claim("https://pulse.app/hospital_id", "9f1c2a3b-4d5e-4f60-8a7b-1c2d3e4f5a6b"),
            new Claim("https://pulse.app/user_name", "hospital@example.com"),
            new Claim("https://pulse.app/roles", "[\"hospital\",\"admin\"]")
        ]));

        var principal = Auth0Claims.CreatePrincipal(token);

        Assert.Equal("7f6d3d2f-4c8a-4f0a-9e7d-2b1c3d4e5f60", principal.FindFirstValue("pulse_user_id"));
        Assert.Equal("9f1c2a3b-4d5e-4f60-8a7b-1c2d3e4f5a6b", principal.FindFirstValue("hospital_id"));
        Assert.Equal("hospital@example.com", principal.FindFirstValue("user_name"));
        Assert.Contains(principal.FindAll("roles"), claim => claim.Value == "hospital");
        Assert.Contains(principal.FindAll("roles"), claim => claim.Value == "admin");
    }

    [Fact]
    public void CreatePrincipal_RejectsMalformedToken()
    {
        Assert.Throws<ServiceUnavailableException>(() => Auth0Claims.CreatePrincipal("not-a-jwt"));
    }
}
