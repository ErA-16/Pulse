namespace Pulse.Auth;

public sealed class Hospital
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? OwnerEmail { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
