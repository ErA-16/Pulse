using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Pulse.Common;

namespace Pulse.Auth;

public sealed class KeycloakAdminClient
{
    private readonly HttpClient _http;
    private readonly ILogger<KeycloakAdminClient> _logger;
    private readonly string _tokenEndpoint;
    private readonly string _adminBase;
    private readonly string _clientId;
    private readonly string _clientSecret;

    public KeycloakAdminClient(HttpClient http, IConfiguration configuration, ILogger<KeycloakAdminClient> logger)
    {
        _http = http;
        _logger = logger;

        var authority = configuration["Keycloak:Authority"]
            ?? throw new InvalidOperationException("Keycloak 'Authority' must be configured.");
        _clientId = configuration["Keycloak:AdminClientId"]
            ?? throw new InvalidOperationException("Keycloak 'AdminClientId' must be configured.");
        _clientSecret = configuration["Keycloak:AdminClientSecret"]
            ?? throw new InvalidOperationException("Keycloak 'AdminClientSecret' must be configured.");

        var authorityUri = new Uri(authority);
        _tokenEndpoint = $"{authority.TrimEnd('/')}/protocol/openid-connect/token";
        _adminBase = $"{authorityUri.Scheme}://{authorityUri.Authority}/admin{authorityUri.AbsolutePath}".TrimEnd('/');
    }

    private async Task<string> GetAdminTokenAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        using var request = new HttpRequestMessage(HttpMethod.Post, _tokenEndpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = _clientId,
                ["client_secret"] = _clientSecret
            })
        };

        using var response = await SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Keycloak admin token request failed with status {Status}.", (int)response.StatusCode);
            throw new ServiceUnavailableException("SIGNUP_UNAVAILABLE", "Sign-up is temporarily unavailable. Try again later.");
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var token = document.RootElement.GetProperty("access_token").GetString();

        if (string.IsNullOrEmpty(token))
        {
            throw new ServiceUnavailableException("SIGNUP_UNAVAILABLE", "Sign-up is temporarily unavailable. Try again later.");
        }

        _logger.LogInformation("Keycloak admin token obtained in {ElapsedMs} ms.", stopwatch.ElapsedMilliseconds);

        return token;
    }

    private async Task<string> GetRoleIdAsync(string token, string roleName, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{_adminBase}/roles/{roleName}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Keycloak role lookup for {RoleName} failed with status {Status}.", roleName, (int)response.StatusCode);
            throw new ServiceUnavailableException("SIGNUP_UNAVAILABLE", "Sign-up is temporarily unavailable. Try again later.");
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var roleId = document.RootElement.GetProperty("id").GetString();

        if (string.IsNullOrEmpty(roleId))
        {
            throw new ServiceUnavailableException("SIGNUP_UNAVAILABLE", "Sign-up is temporarily unavailable. Try again later.");
        }

        return roleId;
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
            _logger.LogError(ex, "Keycloak admin request failed.");
            throw new ServiceUnavailableException("SIGNUP_UNAVAILABLE", "Sign-up is temporarily unavailable. Try again later.");
        }
    }

    private async Task DeleteUserAsync(string userId, string token, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Delete, $"{_adminBase}/users/{userId}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Could not remove Keycloak user {UserId}; status {Status}.", userId, (int)response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not remove Keycloak user {UserId}.", userId);
        }
    }

    public async Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        try
        {
            var token = await GetAdminTokenAsync(cancellationToken);
            await DeleteUserAsync(userId.ToString(), token, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not remove Keycloak user {UserId}.", userId);
        }
    }

    private async Task<Guid> CreateUserAsync(
        string email,
        string password,
        string? roleName,
        Dictionary<string, string[]>? attributes,
        CancellationToken cancellationToken,
        bool enabled = true)
    {
        var token = await GetAdminTokenAsync(cancellationToken);

        var user = new Dictionary<string, object?>
        {
            ["username"] = email,
            ["email"] = email,
            ["emailVerified"] = true,
            ["enabled"] = enabled,
            ["credentials"] = new[]
            {
                new { type = "password", value = password, temporary = false }
            }
        };

        if (attributes is not null)
        {
            user["attributes"] = attributes;
        }

        using var createRequest = new HttpRequestMessage(HttpMethod.Post, $"{_adminBase}/users")
        {
            Content = JsonContent.Create(user)
        };
        createRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var createStopwatch = Stopwatch.StartNew();
        using var createResponse = await SendAsync(createRequest, cancellationToken);
        _logger.LogInformation("Keycloak user creation request finished in {ElapsedMs} ms.", createStopwatch.ElapsedMilliseconds);

        if (createResponse.StatusCode == HttpStatusCode.Conflict)
        {
            throw new ConflictException("ACCOUNT_EXISTS", "An account with this email already exists.");
        }

        if (!createResponse.IsSuccessStatusCode)
        {
            if (createResponse.StatusCode == HttpStatusCode.BadRequest)
            {
                throw new BadRequestException("WEAK_PASSWORD", "The password does not meet the requirements.");
            }

            _logger.LogError("Keycloak user creation failed with status {Status}.", (int)createResponse.StatusCode);
            throw new ServiceUnavailableException("SIGNUP_UNAVAILABLE", "Sign-up is temporarily unavailable. Try again later.");
        }

        var location = createResponse.Headers.Location;
        if (location is null)
        {
            throw new ServiceUnavailableException("SIGNUP_UNAVAILABLE", "Sign-up is temporarily unavailable. Try again later.");
        }

        var userIdText = location.ToString().TrimEnd('/').Split('/').Last();

        if (!Guid.TryParse(userIdText, out var userId))
        {
            _logger.LogError("Keycloak returned an invalid user id.");
            await DeleteUserAsync(userIdText, token, CancellationToken.None);
            throw new ServiceUnavailableException("SIGNUP_UNAVAILABLE", "Sign-up is temporarily unavailable. Try again later.");
        }

        if (roleName is not null)
        {
            try
            {
                var roleStopwatch = Stopwatch.StartNew();
                var roleId = await GetRoleIdAsync(token, roleName, cancellationToken);
                _logger.LogInformation("Keycloak role lookup for {RoleName} finished in {ElapsedMs} ms.", roleName, roleStopwatch.ElapsedMilliseconds);

                using var assignRequest = new HttpRequestMessage(HttpMethod.Post, $"{_adminBase}/users/{userId}/role-mappings/realm")
                {
                    Content = JsonContent.Create(new[] { new { id = roleId, name = roleName } })
                };
                assignRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var assignStopwatch = Stopwatch.StartNew();
                using var assignResponse = await SendAsync(assignRequest, cancellationToken);
                _logger.LogInformation("Keycloak role assignment for {RoleName} finished in {ElapsedMs} ms.", roleName, assignStopwatch.ElapsedMilliseconds);

                if (!assignResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("Assigning the {RoleName} role failed with status {Status}.", roleName, (int)assignResponse.StatusCode);
                    throw new ServiceUnavailableException("SIGNUP_UNAVAILABLE", "Sign-up is temporarily unavailable. Try again later.");
                }
            }
            catch
            {
                await DeleteUserAsync(userIdText, token, CancellationToken.None);
                throw;
            }
        }

        return userId;
    }

    public Task<Guid> CreateHospitalUserAsync(string email, string password, Guid hospitalId, CancellationToken cancellationToken)
    {
        return CreateUserAsync(
            email,
            password,
            "hospital",
            new Dictionary<string, string[]>
            {
                ["hospital_id"] = [hospitalId.ToString()]
            },
            cancellationToken);
    }

    public Task<Guid> CreatePendingRiderUserAsync(string email, string password, CancellationToken cancellationToken)
    {
        return CreateUserAsync(email, password, null, null, cancellationToken, enabled: false);
    }

    public Task<Guid> CreateRiderUserAsync(string email, string password, CancellationToken cancellationToken)
    {
        return CreateUserAsync(email, password, "rider", null, cancellationToken);
    }

    public async Task<Guid?> FindUserIdByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var token = await GetAdminTokenAsync(cancellationToken);

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{_adminBase}/users?email={Uri.EscapeDataString(email)}&exact=true");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Keycloak user lookup failed with status {Status}.", (int)response.StatusCode);
            throw new ServiceUnavailableException("DEMO_SEED_UNAVAILABLE", "Demo rider setup is temporarily unavailable.");
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

        if (document.RootElement.ValueKind != JsonValueKind.Array || document.RootElement.GetArrayLength() == 0)
        {
            return null;
        }

        var userIdText = document.RootElement[0].GetProperty("id").GetString();

        if (!Guid.TryParse(userIdText, out var userId))
        {
            _logger.LogError("Keycloak returned an invalid user id for a demo rider.");
            throw new ServiceUnavailableException("DEMO_SEED_UNAVAILABLE", "Demo rider setup is temporarily unavailable.");
        }

        return userId;
    }

    public async Task EnsureRealmRoleAsync(Guid userId, string roleName, CancellationToken cancellationToken)
    {
        var token = await GetAdminTokenAsync(cancellationToken);
        var roleId = await GetRoleIdAsync(token, roleName, cancellationToken);

        using var getRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"{_adminBase}/users/{userId}/role-mappings/realm");
        getRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var getResponse = await SendAsync(getRequest, cancellationToken);

        if (!getResponse.IsSuccessStatusCode)
        {
            _logger.LogError("Reading realm roles for {UserId} failed with status {Status}.", userId, (int)getResponse.StatusCode);
            throw new ServiceUnavailableException("KEYCLOAK_UNAVAILABLE", "Account access is temporarily unavailable. Please try again shortly.");
        }

        using var rolesDocument = JsonDocument.Parse(await getResponse.Content.ReadAsStringAsync(cancellationToken));

        if (rolesDocument.RootElement.ValueKind == JsonValueKind.Array
            && rolesDocument.RootElement.EnumerateArray().Any(role =>
                string.Equals(role.GetProperty("name").GetString(), roleName, StringComparison.Ordinal)))
        {
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_adminBase}/users/{userId}/role-mappings/realm")
        {
            Content = JsonContent.Create(new[] { new { id = roleId, name = roleName } })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Assigning the {RoleName} role failed with status {Status}.", roleName, (int)response.StatusCode);
            throw new ServiceUnavailableException("KEYCLOAK_UNAVAILABLE", "Account access is temporarily unavailable. Please try again shortly.");
        }
    }

    public async Task SetUserEnabledAsync(Guid userId, bool enabled, CancellationToken cancellationToken)
    {
        var token = await GetAdminTokenAsync(cancellationToken);

        using var getRequest = new HttpRequestMessage(HttpMethod.Get, $"{_adminBase}/users/{userId}");
        getRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var getResponse = await SendAsync(getRequest, cancellationToken);

        if (getResponse.StatusCode == HttpStatusCode.NotFound)
        {
            throw new NotFoundException("KEYCLOAK_USER_NOT_FOUND", "We could not find that account.");
        }

        if (!getResponse.IsSuccessStatusCode)
        {
            _logger.LogError("Reading Keycloak user {UserId} failed with status {Status}.", userId, (int)getResponse.StatusCode);
            throw new ServiceUnavailableException("KEYCLOAK_UNAVAILABLE", "Account access is temporarily unavailable. Please try again shortly.");
        }

        var userJson = await getResponse.Content.ReadAsStringAsync(cancellationToken);
        var userNode = JsonNode.Parse(userJson)
            ?? throw new ServiceUnavailableException("KEYCLOAK_UNAVAILABLE", "Account access is temporarily unavailable. Please try again shortly.");

        userNode["enabled"] = enabled;

        using var putRequest = new HttpRequestMessage(HttpMethod.Put, $"{_adminBase}/users/{userId}")
        {
            Content = new StringContent(userNode.ToJsonString(), Encoding.UTF8, "application/json")
        };
        putRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var putResponse = await SendAsync(putRequest, cancellationToken);

        if (!putResponse.IsSuccessStatusCode)
        {
            _logger.LogError("Updating Keycloak user {UserId} failed with status {Status}.", userId, (int)putResponse.StatusCode);
            throw new ServiceUnavailableException("KEYCLOAK_UNAVAILABLE", "Account access is temporarily unavailable. Please try again shortly.");
        }
    }
}
