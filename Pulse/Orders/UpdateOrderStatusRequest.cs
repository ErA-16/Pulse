using System.ComponentModel.DataAnnotations;

namespace Pulse.Orders;

public sealed record UpdateOrderStatusRequest(
    [Required] OrderStatus? Status,
    [StringLength(256)] string? Reason);
