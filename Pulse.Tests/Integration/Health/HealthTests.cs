using System.Net;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Health;

[Collection("Database")]
public sealed class HealthTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;
    private readonly PulseWebAppFactory _factory;

    public HealthTests(DatabaseFixture database)
    {
        _database = database;
        _factory = new PulseWebAppFactory();
    }

    public Task InitializeAsync() => _database.ResetAsync();

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Get_Health_ReturnsOk()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
