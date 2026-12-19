using System.ComponentModel.DataAnnotations;

namespace Pulse.Auth;

public sealed record ForgotPasswordRequest(
    [Required, EmailAddress, StringLength(256)] string Email);
