namespace Pulse.Common;

public abstract class ApiException(int statusCode, string code, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
}

public sealed class BadRequestException(string code, string message)
    : ApiException(StatusCodes.Status400BadRequest, code, message);

public sealed class UnauthorizedException(string code, string message)
    : ApiException(StatusCodes.Status401Unauthorized, code, message);

public sealed class ForbiddenException(string message)
    : ApiException(StatusCodes.Status403Forbidden, "FORBIDDEN", message);

public sealed class NotFoundException(string code, string message)
    : ApiException(StatusCodes.Status404NotFound, code, message);

public sealed class ConflictException(string code, string message)
    : ApiException(StatusCodes.Status409Conflict, code, message);

public sealed class RuleViolationException(string code, string message)
    : ApiException(StatusCodes.Status422UnprocessableEntity, code, message);

public sealed class ServiceUnavailableException(string code, string message)
    : ApiException(StatusCodes.Status503ServiceUnavailable, code, message);
