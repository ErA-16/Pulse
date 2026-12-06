namespace Pulse.Auth;

public sealed record AuthTokens(
    string AccessToken,
    string RefreshToken,
    string IdToken,
    int ExpiresIn);
