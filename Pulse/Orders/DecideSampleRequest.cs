using System.ComponentModel.DataAnnotations;

namespace Pulse.Orders;

public sealed record DecideSampleRequest(
    [Required] SampleDecision? Decision,
    [MaxLength(256)] string? Reason);
