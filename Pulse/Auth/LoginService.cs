using System.Net;
using System.Security.Claims;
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
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _audience;

    public LoginService(HttpClient http, IConfiguration configuration, ILogger<LoginService> logger)
    {
        _http = http;
        _logger = logger;

        var authority = configuration["Auth0:Authority"]
            ?? throw new InvalidOperationException("Auth0 'Authority' must be configured.");
        _clientId = configuration["Auth0:ClientId"]
            ?? throw new InvalidOperationException("Auth0 'ClientId' must be configured.");
        _clientSecret = configuration["Auth0:ClientSecret"]
            ?? throw new InvalidOperationException("Auth0 'ClientSecret' must be configured.");
        _audience = configuration["Auth0:Audience"]
            ?? throw new InvalidOperationException("Auth0 'Audience' must be configured.");

        _tokenEndpoint = $"{authority.TrimEnd('/')}/oauth/token";
    }

    public async Task<ClaimsPrincipal> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = _clientId,
            ["client_secret"] = _clientSecret,
            ["username"] = request.Email.Trim().ToLowerInvariant(),
            ["password"] = request.Password,
            ["audience"] = _audience,
            ["scope"] = "openid profile email"
        };

        using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, _tokenEndpoint)
        {
            Content = new FormUrlEncodedContent(values)
        };

        using var response = await SendAsync(tokenRequest, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var auth0RequestId = ReadAuth0RequestId(response);

        if (!response.IsSuccessStatusCode)
        {
            HandleTokenFailure(response, body, auth0RequestId);
        }

        var accessToken = ParseAccessToken(body);

        _logger.LogInformation(
            "LoginSucceeded succeeded with Auth0 request id {Auth0RequestId}.",
            auth0RequestId ?? "unknown");

        return Auth0Claims.CreatePrincipal(accessToken);
    }

    private void HandleTokenFailure(
        HttpResponseMessage response,
        string body,
        string? auth0RequestId)
    {
        var errorCode = ReadErrorCode(body);
        _logger.LogWarning(
            "LoginFailed failed with status {Status}, Auth0 error {Error}, and Auth0 request id {Auth0RequestId}.",
            (int)response.StatusCode,
            errorCode,
            auth0RequestId ?? "unknown");

        if (response.StatusCode is HttpStatusCode.BadRequest
            or HttpStatusCode.Unauthorized
            or HttpStatusCode.Forbidden)
        {
            if (errorCode is "unauthorized_client" or "invalid_client" or "unsupported_grant_type")
            {
                throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
            }

            throw new UnauthorizedException("INVALID_CREDENTIALS", "Email or password is incorrect.");
        }

        throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
    }

    private static string ParseAccessToken(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var accessToken = ReadString(document.RootElement, "access_token");

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
            }

            return accessToken;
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

    private static string? ReadAuth0RequestId(HttpResponseMessage response)
    {
        return response.Headers.TryGetValues("x-auth0-requestid", out var values)
            ? values.FirstOrDefault()
            : null;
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
