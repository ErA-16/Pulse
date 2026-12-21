namespace Pulse.Admin;

public sealed record CreatePricingRuleRequest(
    DateTimeOffset EffectiveFrom,
    decimal BaseFeeNgn,
    decimal FeePerKmNgn,
    decimal RoutineMultiplier,
    decimal UrgentMultiplier,
    decimal StatMultiplier,
    int RoutineDeadlineMinutes,
    int UrgentDeadlineMinutes,
    int StatDeadlineMinutes,
    decimal TemperatureMinC,
    decimal TemperatureMaxC,
    string? Notes);

public sealed record PricingRuleResponse(
    int Version,
    DateTimeOffset EffectiveFrom,
    decimal BaseFeeNgn,
    decimal FeePerKmNgn,
    decimal RoutineMultiplier,
    decimal UrgentMultiplier,
    decimal StatMultiplier,
    int RoutineDeadlineMinutes,
    int UrgentDeadlineMinutes,
    int StatDeadlineMinutes,
    decimal TemperatureMinC,
    decimal TemperatureMaxC,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    string? Notes);

public sealed record PricingRulePageResponse(
    IReadOnlyList<PricingRuleResponse> Items,
    string? NextCursor,
    bool HasMore);
