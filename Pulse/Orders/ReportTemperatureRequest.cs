using System.ComponentModel.DataAnnotations;

namespace Pulse.Orders;

public sealed record ReportTemperatureRequest(
    [Range(typeof(decimal), "-50", "50")] decimal TemperatureC,
    [Required, MaxLength(128)] string ReadingId);
