using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Pulse.Tests.Support;

public sealed class FakeKeycloakHandler(FakeKeycloakState state) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        state.Record(request);

        if (state.Handler is not null)
        {
            return await state.Handler(request, cancellationToken);
        }

        var path = request.RequestUri?.AbsolutePath ?? string.Empty;
        var method = request.Method;

        if (method == HttpMethod.Post && path.EndsWith("/protocol/openid-connect/token", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, new { access_token = "test-admin-token" });
        }

        if (method == HttpMethod.Get && path.EndsWith("/roles/hospital", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, new { id = "role-hospital", name = "hospital" });
        }

        if (method == HttpMethod.Get && path.EndsWith("/roles/rider", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, new { id = "role-rider", name = "rider" });
        }

        if (method == HttpMethod.Post && path.EndsWith("/users", StringComparison.Ordinal) && !path.Contains("/role-mappings/"))
        {
            var response = new HttpResponseMessage(HttpStatusCode.Created);
            response.Headers.Location = new Uri($"https://keycloak.test/admin/realms/pulse/users/{Guid.NewGuid()}");
            return response;
        }

        if (method == HttpMethod.Post && path.Contains("/role-mappings/realm", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        if (method == HttpMethod.Delete && path.Contains("/users/", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        if (method == HttpMethod.Get && path.EndsWith("/users", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, Array.Empty<object>());
        }

        if (method == HttpMethod.Get && path.Contains("/users/", StringComparison.Ordinal) && path.EndsWith("/role-mappings/realm", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, Array.Empty<object>());
        }

        if (method == HttpMethod.Get && path.Contains("/users/", StringComparison.Ordinal))
        {
            var id = path.Split('/').Last();
            return Json(HttpStatusCode.OK, new { id, enabled = true, email = "user@test.local", username = "user@test.local" });
        }

        if (method == HttpMethod.Put && path.Contains("/users/", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent($"Unhandled Keycloak request: {method} {request.RequestUri}")
        };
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
