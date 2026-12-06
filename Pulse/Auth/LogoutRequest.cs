using System.ComponentModel.DataAnnotations;

namespace Pulse.Auth;

public sealed record LogoutRequest(
    [Required, StringLength(2048, MinimumLength = 1)] string RefreshToken,
    [StringLength(4096)] string? IdToken);
