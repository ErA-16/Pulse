using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pulse.Common;

namespace Pulse.Orders;

[ApiController]
[Route("api/v1/orders")]
public sealed class OrdersController(
    OrdersService orders,
    CurrentUser user,
    ILogger<OrdersController> logger) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("create-order")]
    public async Task<IActionResult> Create(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var key = idempotencyKey?.Trim();

        if (string.IsNullOrEmpty(key))
        {
            throw new BadRequestException("MISSING_IDEMPOTENCY_KEY", "We could not complete that. Refresh the page and try again.");
        }

        if (key.Length > 128)
        {
            throw new BadRequestException("IDEMPOTENCY_KEY_TOO_LONG", "We could not complete that. Refresh the page and try again.");
        }

        var (order, created) = await orders.CreateAsync(user.HospitalId, user.UserName, key, request, cancellationToken);
        var response = CreateOrderResponse.From(order);

        if (created)
        {
            var location = Url.Action(nameof(GetById), new { id = order.Id });

            if (location is null)
            {
                logger.LogWarning("Could not generate a Location URL for order {OrderId}.", order.Id);
            }
            else
            {
                Response.Headers.Location = location;
            }

            return StatusCode(StatusCodes.Status201Created, response);
        }

        return Ok(response);
    }

    [HttpGet("quote")]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("read-order")]
    public async Task<IActionResult> Quote(
        CancellationToken cancellationToken,
        [FromQuery, Required] Guid? pickupSiteId,
        [FromQuery, Required] Guid? dropoffSiteId)
    {
        var response = await orders.QuoteAsync(
            user.HospitalId,
            pickupSiteId!.Value,
            dropoffSiteId!.Value,
            cancellationToken);
        return Ok(response);
    }

    [HttpGet]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("read-order")]
    public async Task<IActionResult> List(
        CancellationToken cancellationToken,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null)
    {
        if (!OrderStatusParser.TryParse(status, out var parsedStatus))
        {
            throw new BadRequestException("INVALID_STATUS", "The status filter is not valid.");
        }

        var fromUtc = from?.ToUniversalTime();
        var toUtc = to?.ToUniversalTime();

        if (fromUtc is not null && toUtc is not null && fromUtc > toUtc)
        {
            throw new BadRequestException("INVALID_DATE_RANGE", "The from date must not be later than the to date.");
        }

        var response = await orders.GetPageAsync(
            user.HospitalId,
            page,
            pageSize,
            parsedStatus,
            fromUtc,
            toUtc,
            cancellationToken);
        return Ok(response);
    }

    [HttpGet("{id}")]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("read-order")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(user.HospitalId, id, cancellationToken);

        if (order is null)
        {
            throw new NotFoundException("ORDER_NOT_FOUND", "The order was not found.");
        }

        return Ok(order);
    }

    [HttpGet("{id}/tracking")]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("read-order")]
    public async Task<IActionResult> GetTracking(Guid id, CancellationToken cancellationToken)
    {
        var response = await orders.GetTrackingAsync(user.HospitalId, id, cancellationToken);
        return Ok(response);
    }

    [HttpPost("{id}/cancel")]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("cancel-order")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var response = await orders.CancelAsync(user.HospitalId, user.UserName, id, cancellationToken);
        return Ok(response);
    }

    [HttpPost("{id}/status")]
    [Authorize(Roles = "rider")]
    [EnableRateLimiting("order-status")]
    public async Task<IActionResult> UpdateStatus(
        Guid id,
        [FromBody] UpdateOrderStatusRequest request,
        CancellationToken cancellationToken)
    {
        var response = await orders.UpdateStatusAsync(user.KeycloakUserId, user.UserName, id, request, cancellationToken);
        return Ok(response);
    }

    [HttpPost("{id}/temperature")]
    [Authorize(Roles = "rider")]
    [EnableRateLimiting("temperature-report")]
    public async Task<IActionResult> ReportTemperature(
        Guid id,
        [FromBody] ReportTemperatureRequest request,
        CancellationToken cancellationToken)
    {
        var response = await orders.ReportTemperatureAsync(user.KeycloakUserId, id, request, cancellationToken);
        return Ok(response);
    }

    [HttpPost("{id}/sample-decision")]
    [Authorize(Roles = "hospital")]
    [EnableRateLimiting("sample-decision")]
    public async Task<IActionResult> DecideSample(
        Guid id,
        [FromBody] DecideSampleRequest request,
        CancellationToken cancellationToken)
    {
        var response = await orders.DecideSampleAsync(user.HospitalId, user.UserName, id, request, cancellationToken);
        return Ok(response);
    }
}
