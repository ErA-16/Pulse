using System.ComponentModel.DataAnnotations;

namespace Pulse.Hospitals;

public sealed record SaveHospitalSiteRequest(
    [Required, StringLength(128, MinimumLength = 1)] string? Name,
    [Required, StringLength(256, MinimumLength = 1)] string? Address,
    [Required, Range(-90.0, 90.0)] double? Latitude,
    [Required, Range(-180.0, 180.0)] double? Longitude);
