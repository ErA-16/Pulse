using Pulse.Orders;

namespace Pulse.Admin;

public sealed record AdminOrderResponse(
    Guid Id,
    OrderStatus Status,
    Priority Priority,
    SampleType SampleType,
    Guid HospitalId,
    string HospitalName,
    SiteSummary PickupSite,
    SiteSummary DropoffSite,
    decimal Price,
    DateTimeOffset DeadlineAt,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? PickedUpAt,
    DateTimeOffset? InTransitAt,
    DateTimeOffset? CompletedAt,
    Guid? AssignedRiderId,
    string? RiderPhoneNumber,
    string? RiderDisplayName,
    bool? RiderIsAvailable,
    uint Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    TrackingPoint? LatestLocation,
    AdminOpenOffer? OpenOffer);

public sealed record AdminOrderPageResponse(
    IReadOnlyList<AdminOrderResponse> Items,
    string? NextCursor);

public sealed record AdminOpenOffer(
    Guid Id,
    Guid RiderId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt);

public sealed record AdminOrderEventResponse(
    Guid Id,
    DateTimeOffset CreatedAt,
    string Actor,
    OrderStatus? FromStatus,
    OrderStatus ToStatus,
    decimal? Fee,
    int? RuleVersion,
    string? Reason);

public sealed record AdminOrderEventPageResponse(
    IReadOnlyList<AdminOrderEventResponse> Items,
    string? NextCursor);
