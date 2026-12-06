using System.ComponentModel.DataAnnotations;

namespace Pulse.Admin;

public sealed record AdminRiderResponse(
    Guid Id,
    string? Email,
    string? DisplayName,
    string PhoneNumber,
    RiderApprovalStatus ApprovalStatus,
    bool IsAvailable,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt,
    string? ReviewedBy,
    string? RejectionReason,
    Guid? ActiveOrderId);

public sealed record AdminRiderPageResponse(
    IReadOnlyList<AdminRiderResponse> Items,
    string? NextCursor);

public sealed record RejectRiderRequest(
    [Required, StringLength(256, MinimumLength = 1)] string? Reason);
