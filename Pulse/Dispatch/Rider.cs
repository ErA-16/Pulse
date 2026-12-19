using Pulse.Admin;

namespace Pulse.Dispatch;

public sealed class Rider
{
    public Guid Id { get; set; }
    public string Auth0UserId { get; set; } = null!;
    public string? Email { get; set; }
    public string? DisplayName { get; set; }
    public string PhoneNumber { get; set; } = null!;
    public RiderApprovalStatus ApprovalStatus { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewedBy { get; set; }
    public string? RejectionReason { get; set; }
    public bool IsAvailable { get; set; }
    public double? LastLatitude { get; set; }
    public double? LastLongitude { get; set; }
    public DateTimeOffset? LocationUpdatedAt { get; set; }
    public DateTimeOffset? LastOfferedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
