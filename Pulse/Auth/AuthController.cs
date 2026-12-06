using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Pulse.Common;
using Pulse.Demo;

namespace Pulse.Auth;

[ApiController]
[Route("api/v1/auth")]
[AllowAnonymous]
public sealed class AuthController(
    SignupService signup,
    LoginService login,
    IOptions<DemoSettings> demo) : ControllerBase
{
    [HttpPost("signup")]
    [EnableRateLimiting("signup")]
    public async Task<IActionResult> Signup([FromBody] SignupRequest request, CancellationToken cancellationToken)
    {
        var response = await signup.SignupAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("rider-signup")]
    [EnableRateLimiting("rider-signup")]
    public async Task<IActionResult> RiderSignup([FromBody] RiderSignupRequest request, CancellationToken cancellationToken)
    {
        if (!demo.Value.AllowRiderSignup)
        {
            throw new NotFoundException("RIDER_SIGNUP_DISABLED", "Rider sign-up is not available in this demo.");
        }

        var response = await signup.RiderSignupAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var response = await login.LoginAsync(request, cancellationToken);
        return Ok(response);
    }

    [HttpPost("refresh")]
    [EnableRateLimiting("token-refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request, CancellationToken cancellationToken)
    {
        var response = await login.RefreshAsync(request, cancellationToken);
        return Ok(response);
    }

    [HttpPost("logout")]
    [EnableRateLimiting("logout")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken cancellationToken)
    {
        await login.LogoutAsync(request, cancellationToken);
        return NoContent();
    }
}
