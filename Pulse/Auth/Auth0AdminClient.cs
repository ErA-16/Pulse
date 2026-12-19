using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Pulse.Common;

namespace Pulse.Auth;

public sealed class Auth0AdminClient
{
    private const string UnavailableCode = "AUTH_UNAVAILABLE";
    private const string UnavailableMessage = "Account services are temporarily unavailable. Try again later.";

    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly ILogger<Auth0AdminClient> _logger;
    private readonly string _tokenEndpoint;
    private readonly string _managementBase;
    private readonly string _managementAudience;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _connection;

    public Auth0AdminClient(
        HttpClient http,
        IConfiguration configuration,
        IMemoryCache cache,
        ILogger<Auth0AdminClient> logger)
    {
        _http = http;
        _cache = cache;
        _logger = logger;

        var authority = configuration["Auth0:Authority"]
            ?? throw new InvalidOperationException("Auth0 'Authority' must be configured.");
        _clientId = configuration["Auth0:ManagementClientId"]
            ?? throw new InvalidOperationException("Auth0 'ManagementClientId' must be configured.");
        _clientSecret = configuration["Auth0:ManagementClientSecret"]
            ?? throw new InvalidOperationException("Auth0 'ManagementClientSecret' must be configured.");
        _connection = configuration["Auth0:Connection"] ?? "Username-Password-Authentication";

        var authorityUrl = authority.TrimEnd('/');
        _tokenEndpoint = $"{authorityUrl}/oauth/token";
        _managementBase = $"{authorityUrl}/api/v2";
        _managementAudience = (configuration["Auth0:ManagementAudience"] ?? $"{authorityUrl}/api/v2/").TrimEnd('/') + "/";
    }

    private async Task<string> GetManagementTokenAsync(CancellationToken cancellationToken)
    {
        var cacheKey = $"auth0-management-token:{_managementAudience}:{_clientId}";

        if (_cache.TryGetValue(cacheKey, out string? cachedToken) && !string.IsNullOrWhiteSpace(cachedToken))
        {
            return cachedToken;
        }

        var stopwatch = Stopwatch.StartNew();

        using var request = new HttpRequestMessage(HttpMethod.Post, _tokenEndpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = _clientId,
                ["client_secret"] = _clientSecret,
                ["audience"] = _managementAudience
            })
        };

        using var response = await SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Auth0 management token request failed with status {Status}.", (int)response.StatusCode);
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }

        using var document = JsonDocument.Parse(body);
        var token = document.RootElement.TryGetProperty("access_token", out var tokenElement)
            ? tokenElement.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(token))
        {
            _logger.LogError("Auth0 management token response did not contain an access token.");
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }

        var expiresIn = 300;
        if (document.RootElement.TryGetProperty("expires_in", out var expiresElement)
            && expiresElement.TryGetInt32(out var parsedExpires))
        {
            expiresIn = parsedExpires;
        }

        _cache.Set(cacheKey, token, TimeSpan.FromSeconds(Math.Max(30, expiresIn - 60)));
        _logger.LogInformation("Auth0 management token obtained in {ElapsedMs} ms.", stopwatch.ElapsedMilliseconds);

        return token;
    }

    private async Task<string> CreateUserAsync(
        string email,
        string password,
        string? roleName,
        Guid pulseUserId,
        Guid? hospitalId,
        CancellationToken cancellationToken,
        bool enabled = true)
    {
        var token = await GetManagementTokenAsync(cancellationToken);
        var metadata = new Dictionary<string, object?>
        {
            ["roles"] = roleName is null ? Array.Empty<string>() : new[] { roleName },
            ["pulse_user_id"] = pulseUserId.ToString()
        };

        if (hospitalId is not null)
        {
            metadata["hospital_id"] = hospitalId.Value.ToString();
        }

        var user = new Dictionary<string, object?>
        {
            ["email"] = email,
            ["password"] = password,
            ["connection"] = _connection,
            ["email_verified"] = true,
            ["blocked"] = !enabled,
            ["app_metadata"] = metadata
        };

        var stopwatch = Stopwatch.StartNew();
        using var response = await SendManagementAsync(HttpMethod.Post, "/users", user, token, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        _logger.LogInformation("Auth0 user creation request finished in {ElapsedMs} ms.", stopwatch.ElapsedMilliseconds);

        if (response.StatusCode == HttpStatusCode.Conflict || UserExists(body))
        {
            throw new ConflictException("ACCOUNT_EXISTS", "An account with this email already exists.");
        }

        if (response.StatusCode == HttpStatusCode.BadRequest && IsWeakPassword(body))
        {
            throw new BadRequestException("WEAK_PASSWORD", "Use a password between 15 and 72 characters. Avoid 3 or more repeated or sequential characters.");
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Auth0 user creation failed with status {Status}.", (int)response.StatusCode);
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }

        var userId = ReadString(body, "user_id");

        if (string.IsNullOrWhiteSpace(userId))
        {
            _logger.LogError("Auth0 returned no user id after creating a user.");
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }

        return userId;
    }

    private async Task<HttpResponseMessage> SendManagementAsync(
        HttpMethod method,
        string path,
        object? body,
        string token,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, $"{_managementBase}{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await SendAsync(request, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await _http.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(ex, "Auth0 request failed.");
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }
    }

    private async Task PatchUserAsync(
        string userId,
        object body,
        CancellationToken cancellationToken)
    {
        var token = await GetManagementTokenAsync(cancellationToken);

        using var response = await SendManagementAsync(
            HttpMethod.Patch,
            $"/users/{Uri.EscapeDataString(userId)}",
            body,
            token,
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new NotFoundException("ACCOUNT_NOT_FOUND", "We could not find that account.");
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Auth0 user update for {UserId} failed with status {Status}.",
                userId,
                (int)response.StatusCode);

            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }
    }

    public Task<string> CreateHospitalUserAsync(
        string email,
        string password,
        Guid hospitalId,
        CancellationToken cancellationToken)
    {
        return CreateUserAsync(email, password, "hospital", hospitalId, hospitalId, cancellationToken);
    }

    public Task<string> CreatePendingRiderUserAsync(
        string email,
        string password,
        Guid riderId,
        CancellationToken cancellationToken)
    {
        return CreateUserAsync(email, password, null, riderId, null, cancellationToken, enabled: false);
    }

    public Task<string> CreateRiderUserAsync(
        string email,
        string password,
        Guid riderId,
        CancellationToken cancellationToken)
    {
        return CreateUserAsync(email, password, "rider", riderId, null, cancellationToken);
    }

    public async Task<string?> FindUserIdByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var token = await GetManagementTokenAsync(cancellationToken);

        using var response = await SendManagementAsync(
            HttpMethod.Get,
            $"/users-by-email?email={Uri.EscapeDataString(email)}",
            null,
            token,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Auth0 user lookup failed with status {Status}.", (int)response.StatusCode);
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

        if (document.RootElement.ValueKind != JsonValueKind.Array || document.RootElement.GetArrayLength() == 0)
        {
            return null;
        }

        var userId = ReadString(document.RootElement[0].GetRawText(), "user_id");
        return string.IsNullOrWhiteSpace(userId) ? null : userId;
    }

    public Task EnsureRoleAsync(string userId, string roleName, CancellationToken cancellationToken)
    {
        return PatchUserAsync(
            userId,
            new Dictionary<string, object?>
            {
                ["app_metadata"] = new Dictionary<string, object?>
                {
                    ["roles"] = new[] { roleName }
                }
            },
            cancellationToken);
    }

    public Task EnsureRiderUserAsync(
        string userId,
        Guid riderId,
        bool enabled,
        CancellationToken cancellationToken)
    {
        return PatchUserAsync(
            userId,
            new Dictionary<string, object?>
            {
                ["blocked"] = !enabled,
                ["app_metadata"] = new Dictionary<string, object?>
                {
                    ["pulse_user_id"] = riderId.ToString(),
                    ["roles"] = enabled ? new[] { "rider" } : Array.Empty<string>()
                }
            },
            cancellationToken);
    }

    public Task SetUserBlockedAsync(string userId, bool blocked, CancellationToken cancellationToken)
    {
        return PatchUserAsync(
            userId,
            new Dictionary<string, object?>
            {
                ["blocked"] = blocked
            },
            cancellationToken);
    }

    public async Task DeleteUserAsync(string userId, CancellationToken cancellationToken)
    {
        try
        {
            var token = await GetManagementTokenAsync(cancellationToken);

            using var response = await SendManagementAsync(
                HttpMethod.Delete,
                $"/users/{Uri.EscapeDataString(userId)}",
                null,
                token,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Could not remove Auth0 user {UserId}; status {Status}.",
                    userId,
                    (int)response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not remove Auth0 user {UserId}.", userId);
        }
    }

    public async Task<string> CreatePasswordResetTicketAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        var token = await GetManagementTokenAsync(cancellationToken);

        using var response = await SendManagementAsync(
            HttpMethod.Post,
            "/tickets/password-change",
            new Dictionary<string, object?>
            {
                ["user_id"] = userId,
                ["ttl_sec"] = 3600
            },
            token,
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new NotFoundException("ACCOUNT_NOT_FOUND", "We could not find that account.");
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Auth0 password reset ticket failed with status {Status}.", (int)response.StatusCode);
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }

        var ticket = ReadString(body, "ticket");

        if (string.IsNullOrWhiteSpace(ticket))
        {
            _logger.LogError("Auth0 password reset response did not contain a ticket.");
            throw new ServiceUnavailableException(UnavailableCode, UnavailableMessage);
        }

        return ticket;
    }

    private static bool UserExists(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var code = ReadString(document.RootElement.GetRawText(), "code")
                ?? ReadString(document.RootElement.GetRawText(), "errorCode");

            return string.Equals(code, "user_exists", StringComparison.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsWeakPassword(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);

            return document.RootElement.TryGetProperty("message", out var message)
                && message.GetString() is string text
                && text.Contains("PasswordStrengthError", StringComparison.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? ReadString(string json, string name)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty(name, out var element) ? element.GetString() : null;
    }
}
