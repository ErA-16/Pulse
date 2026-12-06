namespace Pulse.Orders;

public sealed class Site
{
    public Guid Id { get; set; }
    public Guid? HospitalId { get; set; }
    public string Name { get; set; } = null!;
    public SiteType Type { get; set; }
    public string Address { get; set; } = null!;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DateTimeOffset? LocationChangedAt { get; set; }
}
