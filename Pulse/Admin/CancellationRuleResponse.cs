using System.ComponentModel.DataAnnotations;

namespace Pulse.Admin;

public sealed record CancellationRuleResponse(
    int Version,
    DateTimeOffset EffectiveFrom,
    decimal CancellationFeePercentBeforePickup,
    decimal CancellationMinimumFeeNgn,
    decimal CancellationFeePercentAfterPickup,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    string? Notes,
    bool IsActive);

public sealed record CancellationRulePageResponse(
    IReadOnlyList<CancellationRuleResponse> Items,
    string? NextCursor);

public sealed record CreateCancellationRuleRequest(
    [Required] DateTimeOffset? EffectiveFrom,
    [Required, Range(typeof(decimal), "0", "100")] decimal? CancellationFeePercentBeforePickup,
    [Required, Range(typeof(decimal), "0", "9999999999.99")] decimal? CancellationMinimumFeeNgn,
    [Required, Range(typeof(decimal), "0", "100")] decimal? CancellationFeePercentAfterPickup,
    [StringLength(256)] string? Notes);
