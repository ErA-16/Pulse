using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Pulse.Routing;

namespace Pulse.Routing;

public sealed class RouteQuery
{
    [BindRequired, Range(-90.0, 90.0)]
    public double FromLatitude { get; init; }

    [BindRequired, Range(-180.0, 180.0)]
    public double FromLongitude { get; init; }

    [BindRequired, Range(-90.0, 90.0)]
    public double ToLatitude { get; init; }

    [BindRequired, Range(-180.0, 180.0)]
    public double ToLongitude { get; init; }
}

[ApiController]
[Route("api/v1/routes")]
public sealed class RoutingController(RouteService routeService) : ControllerBase
{
    [HttpGet("driving")]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("routing")]
    public async Task<IActionResult> GetDrivingRoute(
        [FromQuery] RouteQuery query,
        CancellationToken cancellationToken)
    {
        var route = await routeService.GetDrivingRouteAsync(
            query.FromLatitude,
            query.FromLongitude,
            query.ToLatitude,
            query.ToLongitude,
            cancellationToken);

        return Ok(route);
    }
}
