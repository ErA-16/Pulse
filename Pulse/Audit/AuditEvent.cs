namespace Pulse.Audit;

public sealed class AuditEvent
{
    public long Id { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string ActorType { get; set; } = null!;
    public Guid? ActorId { get; set; }
    public string ActorName { get; set; } = null!;
    public string Action { get; set; } = null!;
    public string EntityType { get; set; } = null!;
    public string EntityId { get; set; } = null!;
    public string? CorrelationId { get; set; }
    public string Details { get; set; } = "{}";
}

public static class AuditActorTypes
{
    public const string Admin = "admin";
    public const string Hospital = "hospital";
    public const string System = "system";
}

public static class AuditEntityTypes
{
    public const string Rider = "rider";
    public const string HospitalSite = "hospital_site";
    public const string CancellationRule = "cancellation_rule";
    public const string PricingRule = "pricing_rule";
}

public static class AuditActions
{
    public const string RiderApproved = "rider.approved";
    public const string RiderRejected = "rider.rejected";
    public const string RiderAvailabilityEnabled = "rider.availability_enabled";
    public const string HospitalSiteCreated = "hospital_site.created";
    public const string HospitalSiteUpdated = "hospital_site.updated";
    public const string CancellationRuleCreated = "cancellation_rule.created";
    public const string PricingRuleCreated = "pricing_rule.created";
}

public static class AuditFilterValues
{
    private static readonly HashSet<string> ActorTypes =
        [AuditActorTypes.Admin, AuditActorTypes.Hospital, AuditActorTypes.System];

    private static readonly HashSet<string> EntityTypes =
        [AuditEntityTypes.Rider, AuditEntityTypes.HospitalSite, AuditEntityTypes.CancellationRule, AuditEntityTypes.PricingRule];

    private static readonly HashSet<string> Actions =
    [
        AuditActions.RiderApproved,
        AuditActions.RiderRejected,
        AuditActions.RiderAvailabilityEnabled,
        AuditActions.HospitalSiteCreated,
        AuditActions.HospitalSiteUpdated,
        AuditActions.CancellationRuleCreated,
        AuditActions.PricingRuleCreated
    ];

    public static bool IsActorType(string? value) => value is null || ActorTypes.Contains(value);
    public static bool IsEntityType(string? value) => value is null || EntityTypes.Contains(value);
    public static bool IsAction(string? value) => value is null || Actions.Contains(value);
}
