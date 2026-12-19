using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Pulse.Common;
using Pulse.Demo;

namespace Pulse.Auth;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    SignupService signup,
    LoginService login,
    PasswordResetService passwordReset,
    DbTicketStore sessions,
    IOptions<DemoSettings> demo,
    IWebHostEnvironment environment) : ControllerBase
{
    [HttpPost("signup")]
    [AllowAnonymous]
    [EnableRateLimiting("signup")]
    public async Task<IActionResult> Signup([FromBody] SignupRequest request, CancellationToken cancellationToken)
    {
        var response = await signup.SignupAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("rider-signup")]
    [AllowAnonymous]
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
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var principal = await login.LoginAsync(request, cancellationToken);

        if (HttpContext.Items.TryGetValue(LoginSessionRotationMiddleware.OldSessionKeyItem, out var oldSessionKey)
            && oldSessionKey is string key)
        {
            await sessions.RemoveAsync(key);
        }

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                AllowRefresh = true
            });

        return Ok(AuthSessionResponse.From(principal));
    }

    [HttpGet("session")]
    [Authorize]
    public IActionResult Session()
    {
        return Ok(AuthSessionResponse.From(User));
    }

    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult Csrf()
    {
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        Response.Cookies.Append(CsrfMiddleware.CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = !environment.IsDevelopment() || Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/v1",
            IsEssential = true,
            Expires = DateTimeOffset.UtcNow.AddHours(8)
        });

        return Ok(new CsrfResponse(token));
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await passwordReset.RequestAsync(request, cancellationToken);
        return Accepted(new
        {
            Message = "If an account exists for that email, a reset link has been sent."
        });
    }

    [HttpPost("logout")]
    [Authorize]
    [EnableRateLimiting("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }
}
