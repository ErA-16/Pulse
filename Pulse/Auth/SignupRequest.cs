using System.ComponentModel.DataAnnotations;

namespace Pulse.Auth;

public sealed record SignupRequest(
    [Required, StringLength(200, MinimumLength = 2)] string HospitalName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password);
