using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pulse.Audit;
using Pulse.Common;
using Pulse.Orders;

namespace Pulse.Admin;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "admin")]
public sealed class AdminController(AdminService admin) : ControllerBase
{
    [HttpGet("riders")]
    [EnableRateLimiting("admin-read")]
    public async Task<IActionResult> GetRiders(
        CancellationToken cancellationToken,
        [FromQuery] string? cursor = null,
        [FromQuery, Range(1, 100)] int limit = 20,
        [FromQuery] string? status = null,
        [FromQuery] string? phone = null,
        [FromQuery] string? email = null,
        [FromQuery] bool? isAvailable = null)
    {
        if (!RiderApprovalStatusParser.TryParse(status, out var parsedStatus))
        {
            throw new BadRequestException("INVALID_RIDER_STATUS", "The rider status filter is not valid.");
        }

        var response = await admin.GetRidersAsync(
            cursor,
            limit,
            parsedStatus,
            phone,
            email,
            isAvailable,
            cancellationToken);
        return Ok(response);
    }

    [HttpGet("riders/{id:guid}")]
    [EnableRateLimiting("admin-read")]
    public async Task<IActionResult> GetRider(Guid id, CancellationToken cancellationToken)
    {
        var response = await admin.GetRiderAsync(id, cancellationToken);

        if (response is null)
        {
            throw new NotFoundException("RIDER_NOT_FOUND", "The rider was not found.");
        }

        return Ok(response);
    }

    [HttpPost("riders/{id:guid}/approve")]
    [EnableRateLimiting("admin-write")]
    public async Task<IActionResult> ApproveRider(Guid id, CancellationToken cancellationToken)
    {
        var response = await admin.ApproveRiderAsync(id, cancellationToken);
        return Ok(response);
    }

    [HttpPost("riders/{id:guid}/reject")]
    [EnableRateLimiting("admin-write")]
    public async Task<IActionResult> RejectRider(
        Guid id,
        [FromBody] RejectRiderRequest request,
        CancellationToken cancellationToken)
    {
        var response = await admin.RejectRiderAsync(id, request.Reason, cancellationToken);
        return Ok(response);
    }

    [HttpGet("cancellation-rules")]
    [EnableRateLimiting("admin-read")]
    public async Task<IActionResult> GetCancellationRules(
        CancellationToken cancellationToken,
        [FromQuery] string? cursor = null,
        [FromQuery, Range(1, 100)] int limit = 20)
    {
        var response = await admin.GetCancellationRulesAsync(cursor, limit, cancellationToken);
        return Ok(response);
    }

    [HttpGet("cancellation-rules/active")]
    [EnableRateLimiting("admin-read")]
    public async Task<IActionResult> GetActiveCancellationRule(CancellationToken cancellationToken)
    {
        var response = await admin.GetActiveCancellationRuleAsync(cancellationToken);

        if (response is null)
        {
            throw new NotFoundException("CANCELLATION_RULE_NOT_FOUND", "No cancellation rule is active.");
        }

        return Ok(response);
    }

    [HttpGet("cancellation-rules/{version:int}")]
    [EnableRateLimiting("admin-read")]
    public async Task<IActionResult> GetCancellationRule(int version, CancellationToken cancellationToken)
    {
        var response = await admin.GetCancellationRuleAsync(version, cancellationToken);

        if (response is null)
        {
            throw new NotFoundException("CANCELLATION_RULE_NOT_FOUND", "The cancellation rule was not found.");
        }

        return Ok(response);
    }

    [HttpPost("cancellation-rules")]
    [EnableRateLimiting("admin-write")]
    public async Task<IActionResult> CreateCancellationRule(
        [FromBody] CreateCancellationRuleRequest request,
        CancellationToken cancellationToken)
    {
        var response = await admin.CreateCancellationRuleAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpGet("orders")]
    [EnableRateLimiting("admin-read")]
    public async Task<IActionResult> GetOrders(
        CancellationToken cancellationToken,
        [FromQuery] string? cursor = null,
        [FromQuery, Range(1, 100)] int limit = 20,
        [FromQuery] string? status = null,
        [FromQuery] Guid? hospitalId = null,
        [FromQuery] Guid? riderId = null,
        [FromQuery] string? priority = null,
        [FromQuery] string? sampleType = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null)
    {
        if (!OrderStatusParser.TryParse(status, out var parsedStatus))
        {
            throw new BadRequestException("INVALID_STATUS", "The status filter is not valid.");
        }

        if (!TryParseEnum<Priority>(priority, out var parsedPriority))
        {
            throw new BadRequestException("INVALID_PRIORITY", "The priority filter is not valid.");
        }

        if (!TryParseEnum<SampleType>(sampleType, out var parsedSampleType))
        {
            throw new BadRequestException("INVALID_SAMPLE_TYPE", "The sample type filter is not valid.");
        }

        var (fromUtc, toUtc) = NormalizeRange(from, to);

        var response = await admin.GetOrdersAsync(
            cursor,
            limit,
            parsedStatus,
            hospitalId,
            riderId,
            parsedPriority,
            parsedSampleType,
            fromUtc,
            toUtc,
            cancellationToken);
        return Ok(response);
    }

    [HttpGet("orders/{id:guid}")]
    [EnableRateLimiting("admin-read")]
    public async Task<IActionResult> GetOrder(Guid id, CancellationToken cancellationToken)
    {
        var response = await admin.GetOrderAsync(id, cancellationToken);

        if (response is null)
        {
            throw new NotFoundException("ORDER_NOT_FOUND", "The order was not found.");
        }

        return Ok(response);
    }

    [HttpGet("orders/{id:guid}/events")]
    [EnableRateLimiting("admin-read")]
    public async Task<IActionResult> GetOrderEvents(
        Guid id,
        CancellationToken cancellationToken,
        [FromQuery] string? cursor = null,
        [FromQuery, Range(1, 100)] int limit = 20)
    {
        var response = await admin.GetOrderEventsAsync(id, cursor, limit, cancellationToken);
        return Ok(response);
    }

    [HttpGet("audit")]
    [EnableRateLimiting("admin-read")]
    public async Task<IActionResult> GetAudit(
        CancellationToken cancellationToken,
        [FromQuery] long? cursor = null,
        [FromQuery, Range(1, 100)] int limit = 20,
        [FromQuery] string? actorType = null,
        [FromQuery] Guid? actorId = null,
        [FromQuery] string? action = null,
        [FromQuery] string? entityType = null,
        [FromQuery] string? entityId = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null)
    {
        if (cursor is < 1)
        {
            throw new BadRequestException("INVALID_CURSOR", "The cursor must be 1 or more.");
        }

        var normalizedActorType = string.IsNullOrWhiteSpace(actorType) ? null : actorType.Trim();
        var normalizedAction = string.IsNullOrWhiteSpace(action) ? null : action.Trim();
        var normalizedEntityType = string.IsNullOrWhiteSpace(entityType) ? null : entityType.Trim();
        var normalizedEntityId = string.IsNullOrWhiteSpace(entityId) ? null : entityId.Trim();

        if (!AuditFilterValues.IsActorType(normalizedActorType))
        {
            throw new BadRequestException("INVALID_ACTOR_TYPE", "The actor type filter is not valid.");
        }

        if (!AuditFilterValues.IsAction(normalizedAction))
        {
            throw new BadRequestException("INVALID_AUDIT_ACTION", "The action filter is not valid.");
        }

        if (!AuditFilterValues.IsEntityType(normalizedEntityType))
        {
            throw new BadRequestException("INVALID_ENTITY_TYPE", "The entity type filter is not valid.");
        }

        var (fromUtc, toUtc) = NormalizeRange(from, to);
        var response = await admin.GetAuditEventsAsync(
            cursor,
            limit,
            normalizedActorType,
            actorId,
            normalizedAction,
            normalizedEntityType,
            normalizedEntityId,
            fromUtc,
            toUtc,
            cancellationToken);
        return Ok(response);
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

    private static bool TryParseEnum<T>(string? value, out T? parsed) where T : struct, Enum
    {
        parsed = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (int.TryParse(value, out _))
        {
            return false;
        }

        var normalized = value.Replace("_", string.Empty).Replace("-", string.Empty);

        if (!Enum.TryParse<T>(normalized, true, out var result) || !Enum.IsDefined(result))
        {
            return false;
        }

        parsed = result;
        return true;
    }
}
