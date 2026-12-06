using System.ComponentModel.DataAnnotations;

namespace Pulse.Auth;

public sealed record RefreshRequest(
    [Required, StringLength(2048, MinimumLength = 1)] string RefreshToken);
