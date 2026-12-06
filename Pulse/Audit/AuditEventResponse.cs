using System.Text.Json;

namespace Pulse.Audit;

public sealed record AuditEventResponse(
    long Id,
    DateTimeOffset OccurredAt,
    string ActorType,
    Guid? ActorId,
    string ActorName,
    string Action,
    string EntityType,
    string EntityId,
    string? CorrelationId,
    JsonElement Details);

public sealed record AuditEventPageResponse(
    IReadOnlyList<AuditEventResponse> Items,
    long? NextCursor);
