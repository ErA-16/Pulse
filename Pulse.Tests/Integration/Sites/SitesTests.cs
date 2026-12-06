using System.Net;
using System.Net.Http.Json;
using Pulse.Hospitals;
using Pulse.Orders;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Sites;

[Collection("Database")]
public sealed class SitesTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;
    private PulseWebAppFactory _factory = null!;

    public SitesTests(DatabaseFixture database)
    {
        _database = database;
    }

    public async Task InitializeAsync()
    {
        await _database.ResetAsync();
        _factory = new PulseWebAppFactory();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task GetPublic_Unauthenticated_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/sites/public");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task GetPublic_AsRider_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "rider", sub: Guid.NewGuid());

        var response = await client.GetAsync("/api/v1/sites/public");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task GetPublic_AsAdmin_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "admin", sub: Guid.NewGuid(), userName: "admin-user");

        var response = await client.GetAsync("/api/v1/sites/public");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task GetPublic_PageZero_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: Guid.NewGuid());

        var response = await client.GetAsync("/api/v1/sites/public?page=0");

        await ApiAssert.HasValidationErrorAsync(response, "page");
    }

    [Fact]
    public async Task GetPublic_PageSizeAboveMax_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: Guid.NewGuid());

        var response = await client.GetAsync("/api/v1/sites/public?pageSize=101");

        await ApiAssert.HasValidationErrorAsync(response, "pageSize");
    }

    [Fact]
    public async Task GetPublic_PageBeyondRange_ReturnsEmptyPage()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: Guid.NewGuid());

        var response = await client.GetAsync("/api/v1/sites/public?page=2147483647&pageSize=20");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<SitePageResponse>();
        Assert.NotNull(body);
        Assert.Empty(body.Items);
        Assert.Equal(2147483647, body.Page);
        Assert.Equal(20, body.PageSize);
        Assert.Equal(0, body.TotalCount);
        Assert.Equal(0, body.TotalPages);
    }

    [Fact]
    public async Task GetHospitalSite_Unauthenticated_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/hospitals/me/site");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task GetHospitalSite_AsRider_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "rider", sub: Guid.NewGuid());

        var response = await client.GetAsync("/api/v1/hospitals/me/site");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task GetHospitalSite_Missing_ReturnsNotFound()
    {
        var hospitalId = Guid.NewGuid();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "h@t.test");
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.GetAsync("/api/v1/hospitals/me/site");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "HOSPITAL_SITE_NOT_FOUND");
    }

    [Fact]
    public async Task SaveHospitalSite_Unauthenticated_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = "Site",
            address = "Addr",
            latitude = 6.5,
            longitude = 3.4
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task SaveHospitalSite_AsRider_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "rider", sub: Guid.NewGuid());

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = "Site",
            address = "Addr",
            latitude = 6.5,
            longitude = 3.4
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task SaveHospitalSite_MissingFields_ReturnsValidationError()
    {
        var hospitalId = Guid.NewGuid();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "h@t.test");
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new { });

        await ApiAssert.HasValidationErrorAsync(response, "Name", "Address", "Latitude", "Longitude");
    }

    [Fact]
    public async Task SaveHospitalSite_OutOfRangeCoordinates_ReturnsValidationError()
    {
        var hospitalId = Guid.NewGuid();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "h@t.test");
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = "Site",
            address = "Addr",
            latitude = 91.0,
            longitude = 181.0
        });

        await ApiAssert.HasValidationErrorAsync(response, "Latitude", "Longitude");
    }

    [Fact]
    public async Task SaveHospitalSite_WhitespaceName_ReturnsValidationFailed()
    {
        var hospitalId = Guid.NewGuid();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "h@t.test");
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = "   ",
            address = "Addr",
            latitude = 6.5,
            longitude = 3.4
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Equal(0, await DbAssert.CountAsync<Site>(_database));
    }

    [Fact]
    public async Task SaveHospitalSite_LocationChangeWithinCooldown_ReturnsConflict()
    {
        var hospitalId = Guid.NewGuid();
        var now = _factory.TimeProvider.GetUtcNow();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "h@t.test");
            await TestData.SeedSiteAsync(db, hospitalId, name: "Site", address: "Addr", latitude: 6.5, longitude: 3.4, locationChangedAt: now.AddDays(-1));
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = "Site",
            address = "Addr",
            latitude = 6.6,
            longitude = 3.5
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "HOSPITAL_LOCATION_COOLDOWN");
    }

    [Fact]
    public async Task SaveHospitalSite_WhitespaceAddress_ReturnsValidationFailed()
    {
        var hospitalId = Guid.NewGuid();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "wa@test.local");
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = "Site",
            address = "   ",
            latitude = 6.5,
            longitude = 3.4
        });

        await ApiAssert.HasValidationErrorAsync(response, "Address");
    }

    [Fact]
    public async Task SaveHospitalSite_NameTooLong_ReturnsValidationFailed()
    {
        var hospitalId = Guid.NewGuid();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "nl@test.local");
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = new string('n', 129),
            address = "Addr",
            latitude = 6.5,
            longitude = 3.4
        });

        await ApiAssert.HasValidationErrorAsync(response, "Name");
    }

    [Fact]
    public async Task SaveHospitalSite_AddressTooLong_ReturnsValidationFailed()
    {
        var hospitalId = Guid.NewGuid();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "al@test.local");
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = "Site",
            address = new string('a', 257),
            latitude = 6.5,
            longitude = 3.4
        });

        await ApiAssert.HasValidationErrorAsync(response, "Address");
    }

    [Fact]
    public async Task SaveHospitalSite_CoordinateOutOfRange_ReturnsValidationFailed()
    {
        var hospitalId = Guid.NewGuid();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "co@test.local");
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = "Site",
            address = "Addr",
            latitude = 91.0,
            longitude = 3.4
        });

        await ApiAssert.HasValidationErrorAsync(response, "Latitude");
    }

    [Fact]
    public async Task SaveHospitalSite_NameOnlyChangeDuringCooldown_Succeeds()
    {
        var hospitalId = Guid.NewGuid();
        var now = _factory.TimeProvider.GetUtcNow();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "nc@test.local");
            await TestData.SeedSiteAsync(db, hospitalId, name: "Old", address: "Addr", latitude: 6.5, longitude: 3.4, locationChangedAt: now.AddDays(-1));
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = "New Name",
            address = "Addr",
            latitude = 6.5,
            longitude = 3.4
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SaveHospitalSite_NoChange_Succeeds()
    {
        var hospitalId = Guid.NewGuid();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, id: hospitalId, email: "ns@test.local");
            await TestData.SeedSiteAsync(db, hospitalId, name: "Same", address: "Addr", latitude: 6.5, longitude: 3.4);
        }

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: hospitalId);

        var response = await client.PutAsJsonAsync("/api/v1/hospitals/me/site", new
        {
            name = "Same",
            address = "Addr",
            latitude = 6.5,
            longitude = 3.4
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
