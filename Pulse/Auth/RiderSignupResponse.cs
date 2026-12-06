namespace Pulse.Auth;

public sealed record RiderSignupResponse(Guid Id, string PhoneNumber, string Email, string Status);
