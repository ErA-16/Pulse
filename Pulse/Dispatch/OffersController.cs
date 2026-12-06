using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pulse.Common;

namespace Pulse.Dispatch;

[ApiController]
[Route("api/v1/offers")]
public sealed class OffersController(OfferService offers, CurrentUser user) : ControllerBase
{
    [HttpPost("{id}/accept")]
    [Authorize(Roles = "rider")]
    [EnableRateLimiting("offer-response")]
    public async Task<IActionResult> Accept(Guid id, CancellationToken cancellationToken)
    {
        var response = await offers.AcceptAsync(user.KeycloakUserId, user.UserName, id, cancellationToken);
        return Ok(response);
    }

    [HttpPost("{id}/decline")]
    [Authorize(Roles = "rider")]
    [EnableRateLimiting("offer-response")]
    public async Task<IActionResult> Decline(Guid id, CancellationToken cancellationToken)
    {
        var response = await offers.DeclineAsync(user.KeycloakUserId, id, cancellationToken);
        return Ok(response);
    }

    [HttpGet("current")]
    [Authorize(Roles = "rider")]
    [EnableRateLimiting("offer-current")]
    public async Task<IActionResult> Current(CancellationToken cancellationToken)
    {
        var response = await offers.GetCurrentAsync(user.KeycloakUserId, cancellationToken);

        if (response is null)
        {
            return NoContent();
        }

        return Ok(response);
    }
}
