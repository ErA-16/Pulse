using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pulse.Common;

namespace Pulse.Hospitals;

[ApiController]
[Route("api/v1/hospitals/me/site")]
public sealed class HospitalSitesController(HospitalSiteService sites, CurrentUser user) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("hospital-site-read")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var site = await sites.GetAsync(user.HospitalId, cancellationToken);

        if (site is null)
        {
            throw new NotFoundException("HOSPITAL_SITE_NOT_FOUND", "The hospital site was not found.");
        }

        return Ok(site);
    }

    [HttpPut]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("hospital-site-write")]
    public async Task<IActionResult> Save([FromBody] SaveHospitalSiteRequest request, CancellationToken cancellationToken)
    {
        var (site, created) = await sites.SaveAsync(user.HospitalId, request, cancellationToken);

        if (created)
        {
            var location = Url.Action(nameof(Get));
            return Created(location, site);
        }

        return Ok(site);
    }
}
