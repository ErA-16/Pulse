using System.Net;
using System.Text.Json;
using Pulse.Common;

namespace Pulse.Auth;

public sealed class LoginService
{
    private const string UnavailableCode = "SIGN_IN_UNAVAILABLE";
    private const string UnavailableMessage = "Sign-in is not available right now. Try again later.";

    private readonly HttpClient _http;
    private readonly ILogger<LoginService> _logger;
    private readonly string _tokenEndpoint;
    private readonly string _logoutEndpoint;
    private readonly string _clientId;

    public LoginService(HttpClient http, IConfiguration configuration, ILogger<LoginService> logger)
    {
        _http = http;
        _logger = logger;

        var authority = configuration["Keycloak:Authority"]
            ?? throw new InvalidOperationException("Keycloak 'Authority' must be configured.");
        _clientId = configuration["Keycloak:LoginClientId"]
            ?? configuration["Keycloak:Audience"]
            ?? throw new InvalidOperationException("Keycloak 'LoginClientId' must be configured.");

        var authorityUrl = authority.TrimEnd('/');
        _tokenEndpoint = $"{authorityUrl}/protocol/openid-connect/token";
        _logoutEndpoint = $"{authorityUrl}/protocol/openid-connect/logout";
    }

    public async Task<AuthTokens> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = _clientId,
            ["username"] = request.Email.Trim().ToLowerInvariant(),
            ["password"] = request.Password
        };

        return await ExchangeAsync(values, false, cancellationToken);
    }

    public async Task<AuthTokens> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = _clientId,
            ["refresh_token"] = request.RefreshToken
        };

        return await ExchangeAsync(values, true, cancellationToken);
    }

    public async Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, string>
        {
            ["client_id"] = _clientId,
            ["refresh_token"] = request.RefreshToken
        };

        if (!string.IsNullOrWhiteSpace(request.IdToken))
        {
            values["id_token_hint"] = request.IdToken;
        }

        try
        {
            using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, _logoutEndpoint)
            {
                Content = new FormUrlEncodedContent(values)
            };

            using var response = await SendAsync(logoutRequest, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Keycloak sign-out failed with status {Status}.", (int)response.StatusCode);
            }
        }
        catch (Exception ex) when (ex is ServiceUnavailableException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning("Keycloak sign-out could not be completed: {Message}", ex.Message);
        }
    }

    private async Task<AuthTokens> ExchangeAsync(
        Dictionary<string, string> values,
        bool isRefresh,
        CancellationToken cancellationToken)
    {
        var unauthorizedCode = isRefresh ? "SESSION_EXPIRED" : "INVALID_CREDENTIALS";
        var unauthorizedMessage = isRefresh
            ? "Your session has ended. Sign in again."
            : "Email or password is incorrect.";

        using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, _tokenEndpoint)
        {
            Content = new FormUrlEncodedContent(values)
        };

        using var response = await SendAsync(tokenRequest, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            HandleTokenFailure(response, body, unauthorizedCode, unauthorizedMessage);
        }

        return ParseTokens(body);
    }

    private void HandleTokenFailure(
        HttpResponseMessage response,
        string body,
        string unauthorizedCode,
        string unauthorizedMessage)
    {
        var errorCode = ReadErrorCode(body);
        _logger.LogWarning(
            "Keycloak token request failed with status {Status} and error {Error}.",
            (int)response.StatusCode,
            errorCode);

        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
        {
            if (errorCode is "unauthorized_client" or "invalid_client" or "unsupported_grant_type")
            {
                throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
            }

            throw new UnauthorizedException(unauthorizedCode, unauthorizedMessage);
        }

        throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
    }

    private static AuthTokens ParseTokens(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            var accessToken = ReadString(root, "access_token");
            var refreshToken = ReadString(root, "refresh_token");

            if (string.IsNullOrWhiteSpace(accessToken) || string.IsNullOrWhiteSpace(refreshToken))
            {
                throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
            }

            var expiresIn = 300;
            if (root.TryGetProperty("expires_in", out var expiresElement)
                && expiresElement.TryGetInt32(out var parsedExpires))
            {
                expiresIn = parsedExpires;
            }

            var idToken = ReadString(root, "id_token") ?? string.Empty;

            return new AuthTokens(accessToken, refreshToken, idToken, expiresIn);
        }
        catch (JsonException)
        {
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }
    }

    private static string? ReadString(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var element) ? element.GetString() : null;
    }

    private static string ReadErrorCode(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var element))
            {
                return element.GetString() ?? "unknown";
            }
        }
        catch (JsonException)
        {
        }

        return "unknown";
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _http.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }
        catch (HttpRequestException)
        {
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }
    }
}
