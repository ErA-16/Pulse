using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pulse.Common;

namespace Pulse.Tests.Support;

public static class ApiAssert
{
    public static async Task<ApiError> ReadErrorAsync(HttpResponseMessage response)
    {
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        return error!;
    }

    public static async Task<ApiError> HasErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(code, error.Code);
        return error;
    }

    public static async Task<ApiError> HasValidationErrorAsync(HttpResponseMessage response, params string[] fieldNames)
    {
        var error = await HasErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.NotNull(error.Details);
        var json = JsonSerializer.Serialize(error.Details);
        using var doc = JsonDocument.Parse(json);
        foreach (var field in fieldNames)
        {
            Assert.True(doc.RootElement.TryGetProperty(field, out _), $"Expected validation detail for '{field}'. Actual: {json}");
        }

        return error;
    }
}
