using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pulse.Common;
using Pulse.Orders;

namespace Pulse.Dispatch;

public sealed class RiderHistoryQuery
{
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;

    public string? Status { get; init; }

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }
}

[ApiController]
[Route("api/v1/riders")]
public sealed class RidersController(RiderService riders, CurrentUser user) : ControllerBase
{
    [HttpGet("me")]
    [Authorize(Roles = "rider")]
    [EnableRateLimiting("rider-account-read")]
    public async Task<IActionResult> GetMe(CancellationToken cancellationToken)
    {
        var response = await riders.GetAsync(user.KeycloakUserId, cancellationToken);
        return Ok(response);
    }

    [HttpGet("me/history")]
    [Authorize(Roles = "rider")]
    [EnableRateLimiting("rider-history")]
    public async Task<IActionResult> GetHistory(
        [FromQuery] RiderHistoryQuery query,
        CancellationToken cancellationToken)
    {
        if (!OrderStatusParser.TryParseFinished(query.Status, out var parsedStatus))
        {
            throw new BadRequestException("INVALID_HISTORY_STATUS", "The history status filter is not valid.");
        }

        var (fromUtc, toUtc) = NormalizeRange(query.From, query.To);

        var response = await riders.GetHistoryPageAsync(
            user.KeycloakUserId,
            query.Page,
            query.PageSize,
            parsedStatus,
            fromUtc,
            toUtc,
            cancellationToken);
        return Ok(response);
    }

    [HttpGet("me/earnings")]
    [Authorize(Roles = "rider")]
    [EnableRateLimiting("rider-history")]
    public async Task<IActionResult> GetEarnings(
        CancellationToken cancellationToken,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null)
    {
        var (fromUtc, toUtc) = NormalizeRange(from, to);

        var response = await riders.GetEarningsAsync(
            user.KeycloakUserId,
            fromUtc,
            toUtc,
            cancellationToken);
        return Ok(response);
    }

    [HttpPut("me/availability")]
    [Authorize(Roles = "rider")]
    [EnableRateLimiting("rider-account-write")]
    public async Task<IActionResult> SetAvailability([FromBody] RiderAvailabilityRequest request, CancellationToken cancellationToken)
    {
        await riders.SetAvailabilityAsync(user.KeycloakUserId, request.IsAvailable!.Value, cancellationToken);
        return NoContent();
    }

    [HttpPut("me/location")]
    [Authorize(Roles = "rider")]
    [EnableRateLimiting("rider-location")]
    public async Task<IActionResult> UpdateLocation([FromBody] UpdateRiderLocationRequest request, CancellationToken cancellationToken)
    {
        await riders.UpdateLocationAsync(
            user.KeycloakUserId,
            request.Latitude!.Value,
            request.Longitude!.Value,
            cancellationToken);
        return NoContent();
    }

    private static (DateTimeOffset? From, DateTimeOffset? To) NormalizeRange(
        DateTimeOffset? from,
        DateTimeOffset? to)
    {
        var fromUtc = from?.ToUniversalTime();
        var toUtc = to?.ToUniversalTime();

        if (fromUtc is not null && toUtc is not null && fromUtc > toUtc)
        {
            throw new BadRequestException("INVALID_DATE_RANGE", "The from date must not be later than the to date.");
        }

        return (fromUtc, toUtc);
    }
}
