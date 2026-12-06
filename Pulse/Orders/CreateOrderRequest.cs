using System.ComponentModel.DataAnnotations;

namespace Pulse.Orders;

public sealed record CreateOrderRequest(
    [Required] Guid? PickupSiteId,
    [Required] Guid? DropoffSiteId,
    [Required] Priority? Priority,
    [Required] SampleType? SampleType);
