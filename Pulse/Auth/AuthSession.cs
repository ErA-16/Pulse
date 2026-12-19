namespace Pulse.Auth;

public sealed class AuthSession
{
    public string Id { get; set; } = null!;
    public string Subject { get; set; } = null!;
    public byte[] Ticket { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
