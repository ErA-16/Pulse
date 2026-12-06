namespace Pulse.Routing;

public sealed record RouteCoordinate(double Latitude, double Longitude);

public sealed record RouteResponse(
    IReadOnlyList<RouteCoordinate> Geometry,
    double DistanceMeters,
    double DurationSeconds,
    string Attribution);
