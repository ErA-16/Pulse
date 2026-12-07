using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pulse.Common;

namespace Pulse.Tests.Unit.Common;

public sealed class AppExceptionHandlerTests
{
    private static async Task<(int Status, ApiError? Error)> InvokeAsync(Exception exception)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider();

        var handler = new AppExceptionHandler(NullLogger<AppExceptionHandler>.Instance);
        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        context.Response.Body.Position = 0;
        var error = await JsonSerializer.DeserializeAsync<ApiError>(context.Response.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        return (context.Response.StatusCode, error);
    }

    [Fact]
    public async Task MapsBadRequestException()
    {
        var (status, error) = await InvokeAsync(new BadRequestException("BAD", "bad input"));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.NotNull(error);
        Assert.Equal("BAD", error.Code);
        Assert.Equal("bad input", error.Message);
    }

    [Fact]
    public async Task MapsForbiddenException()
    {
        var (status, error) = await InvokeAsync(new ForbiddenException("no access"));

        Assert.Equal(StatusCodes.Status403Forbidden, status);
        Assert.NotNull(error);
        Assert.Equal("FORBIDDEN", error.Code);
        Assert.Equal("no access", error.Message);
    }

    [Fact]
    public async Task MapsNotFoundException()
    {
        var (status, error) = await InvokeAsync(new NotFoundException("MISSING", "not found"));

        Assert.Equal(StatusCodes.Status404NotFound, status);
        Assert.NotNull(error);
        Assert.Equal("MISSING", error.Code);
        Assert.Equal("not found", error.Message);
    }

    [Fact]
    public async Task MapsConflictException()
    {
        var (status, error) = await InvokeAsync(new ConflictException("CONFLICT", "conflict"));

        Assert.Equal(StatusCodes.Status409Conflict, status);
        Assert.NotNull(error);
        Assert.Equal("CONFLICT", error.Code);
        Assert.Equal("conflict", error.Message);
    }

    [Fact]
    public async Task MapsRuleViolationException()
    {
        var (status, error) = await InvokeAsync(new RuleViolationException("RULE", "rule"));

        Assert.Equal(StatusCodes.Status422UnprocessableEntity, status);
        Assert.NotNull(error);
        Assert.Equal("RULE", error.Code);
        Assert.Equal("rule", error.Message);
    }

    [Fact]
    public async Task MapsServiceUnavailableException()
    {
        var (status, error) = await InvokeAsync(new ServiceUnavailableException("DOWN", "down"));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, status);
        Assert.NotNull(error);
        Assert.Equal("DOWN", error.Code);
        Assert.Equal("down", error.Message);
    }

    [Fact]
    public async Task MapsUnknownExceptionToSafe500()
    {
        var (status, error) = await InvokeAsync(new InvalidOperationException("secret details"));

        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        Assert.NotNull(error);
        Assert.Equal("INTERNAL_ERROR", error.Code);
        Assert.Equal("We could not complete that. Please try again.", error.Message);
        Assert.DoesNotContain("secret details", error.Message);
    }
}