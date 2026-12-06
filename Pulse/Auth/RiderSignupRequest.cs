using System.ComponentModel.DataAnnotations;

namespace Pulse.Auth;

public sealed record RiderSignupRequest(
    [Required, StringLength(128, MinimumLength = 2)] string DisplayName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [Required, StringLength(32, MinimumLength = 7)] string PhoneNumber);
