using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pulse.Hospitals;

namespace Pulse.Orders;

[ApiController]
[Route("api/v1/sites")]
public sealed class SitesController(HospitalSiteService sites) : ControllerBase
{
    [HttpGet("public")]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("read-order")]
    public async Task<IActionResult> GetPublic(
        CancellationToken cancellationToken,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20)
    {
        var response = await sites.GetPublicPageAsync(page, pageSize, cancellationToken);
        return Ok(response);
    }
}
