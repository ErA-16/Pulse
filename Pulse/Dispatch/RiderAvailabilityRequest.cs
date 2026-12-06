using System.ComponentModel.DataAnnotations;

namespace Pulse.Dispatch;

public sealed record RiderAvailabilityRequest([Required] bool? IsAvailable);
