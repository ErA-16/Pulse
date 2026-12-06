namespace Pulse.Dispatch;

public sealed record RiderResponse(Guid Id, string? DisplayName, string PhoneNumber, bool IsAvailable, Admin.RiderApprovalStatus ApprovalStatus);

public sealed record RiderEarningsResponse(
    decimal TotalEarnings,
    int DeliveredCount,
    DateTimeOffset? From,
    DateTimeOffset? To);
