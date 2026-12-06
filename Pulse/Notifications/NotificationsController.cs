using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pulse.Common;
using Pulse.Dispatch;

namespace Pulse.Notifications;

[ApiController]
[Route("api/v1/notifications")]
[Authorize(Roles = "hospital,rider")]
[EnableRateLimiting("notifications")]
public sealed class NotificationsController(
    NotificationService notifications,
    RiderService riders,
    CurrentUser user) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        CancellationToken cancellationToken,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery] bool unreadOnly = false)
    {
        var (recipientType, recipientId) = await ResolveRecipientAsync(cancellationToken);
        var response = await notifications.GetPageAsync(
            recipientType,
            recipientId,
            page,
            pageSize,
            unreadOnly,
            cancellationToken);
        return Ok(response);
    }

    [HttpPost("{id}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        var (recipientType, recipientId) = await ResolveRecipientAsync(cancellationToken);
        await notifications.MarkReadAsync(recipientType, recipientId, id, cancellationToken);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        var (recipientType, recipientId) = await ResolveRecipientAsync(cancellationToken);
        await notifications.MarkAllReadAsync(recipientType, recipientId, cancellationToken);
        return NoContent();
    }

    private async Task<(NotificationRecipientType RecipientType, Guid RecipientId)> ResolveRecipientAsync(
        CancellationToken cancellationToken)
    {
        if (User.IsInRole("rider"))
        {
            var rider = await riders.GetAsync(user.KeycloakUserId, cancellationToken);
            if (rider.ApprovalStatus != Admin.RiderApprovalStatus.Approved)
            {
                throw new Common.ForbiddenException("The rider account is not approved.");
            }

            return (NotificationRecipientType.Rider, rider.Id);
        }

        if (User.IsInRole("hospital"))
        {
            return (NotificationRecipientType.Hospital, user.HospitalId);
        }

        throw new Common.ForbiddenException("The recipient is not registered.");
    }
}
