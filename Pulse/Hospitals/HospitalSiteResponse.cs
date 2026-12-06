using Pulse.Orders;

namespace Pulse.Hospitals;

public sealed record HospitalSiteResponse(
    Guid Id,
    string Name,
    SiteType Type,
    string Address,
    double Latitude,
    double Longitude,
    DateTimeOffset? NextLocationChangeAt);
