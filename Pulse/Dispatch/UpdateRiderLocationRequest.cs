using System.ComponentModel.DataAnnotations;

namespace Pulse.Dispatch;

public sealed record UpdateRiderLocationRequest(
    [Required, Range(-90.0, 90.0)] double? Latitude,
    [Required, Range(-180.0, 180.0)] double? Longitude);
