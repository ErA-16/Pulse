using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Pulse.Common;

namespace Pulse.Tests.Unit.Common;

public sealed class CurrentUserTests
{
    private sealed class TestHttpContextAccessor(HttpContext? context) : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; } = context;
    }

    private static CurrentUser CreateUser(params Claim[] claims)
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))
        };
        return new CurrentUser(new TestHttpContextAccessor(context));
    }

    [Fact]
    public void HospitalId_Throws_WhenNoHttpContext()
    {
        var user = new CurrentUser(new TestHttpContextAccessor(null));

        Assert.Throws<ForbiddenException>(() => user.HospitalId);
    }

    [Fact]
    public void HospitalId_Throws_WhenClaimMissing()
    {
        var user = CreateUser();

        Assert.Throws<ForbiddenException>(() => user.HospitalId);
    }

    [Fact]
    public void HospitalId_Throws_WhenClaimInvalid()
    {
        var user = CreateUser(new Claim("hospital_id", "not-a-guid"));

        Assert.Throws<ForbiddenException>(() => user.HospitalId);
    }

    [Fact]
    public void HospitalId_ReturnsValue_WhenValid()
    {
        var id = Guid.NewGuid();
        var user = CreateUser(new Claim("hospital_id", id.ToString()));

        Assert.Equal(id, user.HospitalId);
    }

    [Fact]
    public void KeycloakUserId_Throws_WhenClaimMissing()
    {
        var user = CreateUser();

        Assert.Throws<ForbiddenException>(() => user.KeycloakUserId);
    }

    [Fact]
    public void KeycloakUserId_Throws_WhenClaimInvalid()
    {
        var user = CreateUser(new Claim("sub", "bad"));

        Assert.Throws<ForbiddenException>(() => user.KeycloakUserId);
    }

    [Fact]
    public void KeycloakUserId_ReturnsValue_WhenValid()
    {
        var id = Guid.NewGuid();
        var user = CreateUser(new Claim("sub", id.ToString()));

        Assert.Equal(id, user.KeycloakUserId);
    }

    [Fact]
    public void UserName_Throws_WhenClaimMissing()
    {
        var user = CreateUser();

        Assert.Throws<ForbiddenException>(() => user.UserName);
    }

    [Fact]
    public void UserName_Throws_WhenClaimWhitespace()
    {
        var user = CreateUser(new Claim("preferred_username", "   "));

        Assert.Throws<ForbiddenException>(() => user.UserName);
    }

    [Fact]
    public void UserName_ReturnsValue_WhenValid()
    {
        var user = CreateUser(new Claim("preferred_username", "alice"));

        Assert.Equal("alice", user.UserName);
    }
}