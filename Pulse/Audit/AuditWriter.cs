using System.Text.Json;
using Pulse.Common;

namespace Pulse.Audit;

public sealed class AuditWriter(
    CurrentUser user,
    IHttpContextAccessor accessor,
    TimeProvider timeProvider)
{
    public AuditEvent Create(
        string actorType,
        string action,
        string entityType,
        string entityId,
        object details)
    {
        return new AuditEvent
        {
            OccurredAt = timeProvider.GetUtcNow(),
            ActorType = actorType,
            ActorId = actorType == AuditActorTypes.Hospital ? user.HospitalId : user.KeycloakUserId,
            ActorName = user.UserName,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            CorrelationId = accessor.HttpContext?.TraceIdentifier,
            Details = JsonSerializer.Serialize(details)
        };
    }
}
