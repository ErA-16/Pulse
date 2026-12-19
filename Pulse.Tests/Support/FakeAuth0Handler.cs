using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;

namespace Pulse.Tests.Support;

public sealed class FakeAuth0Handler(FakeAuth0State state) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        state.Record(request);

        if (state.Handler is not null)
        {
            return await state.Handler(request, cancellationToken);
        }

        var path = request.RequestUri?.AbsolutePath ?? string.Empty;
        var method = request.Method;

        if (method == HttpMethod.Post && path.EndsWith("/oauth/token", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, new
            {
                access_token = CreateAccessToken(state),
                refresh_token = "test-refresh-token",
                id_token = "test-id-token",
                expires_in = 3600,
                token_type = "Bearer"
            });
        }

        if (method == HttpMethod.Post && path.EndsWith("/oauth/revoke", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        if (method == HttpMethod.Get && path.EndsWith("/users-by-email", StringComparison.Ordinal))
        {
            var email = ReadQueryValue(request.RequestUri?.Query, "email");

            if (email is not null && state.UsersByEmail.TryGetValue(email, out var existingUserId))
            {
                return Json(HttpStatusCode.OK, new[] { new { user_id = existingUserId } });
            }

            return Json(HttpStatusCode.OK, Array.Empty<object>());
        }

        if (method == HttpMethod.Post && path.EndsWith("/users", StringComparison.Ordinal))
        {
            var body = request.Content is null
                ? "{}"
                : await request.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(body);

            var email = document.RootElement.TryGetProperty("email", out var emailElement)
                ? emailElement.GetString()
                : null;

            var userId = $"auth0|{Guid.NewGuid():N}";

            if (!string.IsNullOrWhiteSpace(email))
            {
                state.UsersByEmail[email] = userId;
            }

            return Json(HttpStatusCode.Created, new { user_id = userId });
        }

        if (method == HttpMethod.Get && path.EndsWith("/roles", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, Array.Empty<object>());
        }

        if (method == HttpMethod.Post && path.Contains("/roles", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        if (method == HttpMethod.Patch && path.Contains("/users/", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        if (method == HttpMethod.Delete && path.Contains("/users/", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        if (method == HttpMethod.Post && path.EndsWith("/tickets/password-change", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, new { ticket = "https://auth0.test/password-reset" });
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent($"Unhandled Auth0 request: {method} {request.RequestUri}")
        };
    }

    private static string CreateAccessToken(FakeAuth0State state)
    {
        var claims = new List<Claim>
        {
            new("sub", state.Subject),
            new("https://pulse.app/pulse_user_id", state.PulseUserId),
            new("https://pulse.app/user_name", state.UserName),
            new("https://pulse.app/roles", JsonSerializer.Serialize(state.Roles))
        };

        if (!string.IsNullOrWhiteSpace(state.HospitalId))
        {
            claims.Add(new Claim("https://pulse.app/hospital_id", state.HospitalId));
        }

        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: claims));
    }

    private static string? ReadQueryValue(string? query, string key)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return null;
        }

        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split('=', 2);

            if (pieces.Length == 2 && string.Equals(pieces[0], key, StringComparison.Ordinal))
            {
                return Uri.UnescapeDataString(pieces[1]);
            }
        }

        return null;
    }

    public static HttpResponseMessage Json(HttpStatusCode status, object value)
    {
        return new HttpResponseMessage(status)
        {
            Content = JsonContent.Create(value)
        };
    }

    public static HttpResponseMessage Text(HttpStatusCode status, string text = "")
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(text)
        };
    }
}
