using System.Net;
using System.Net.Http.Json;
using System.Text;
using Pulse.Auth;
using Pulse.Data;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Auth;

[Collection("Database")]
public sealed class AuthTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;
    private PulseWebAppFactory _factory = null!;

    public AuthTests(DatabaseFixture database)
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
    public async Task Signup_MissingFields_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new { });

        await ApiAssert.HasValidationErrorAsync(response, "HospitalName", "Email", "Password");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
        Assert.Empty(_factory.KeycloakState.Requests);
    }

    [Fact]
    public async Task Signup_ShortName_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "A",
            email = "a@b.com",
            password = "Password1!"
        });

        await ApiAssert.HasValidationErrorAsync(response, "HospitalName");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
    }

    [Fact]
    public async Task Signup_InvalidEmail_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Good Hospital",
            email = "not-an-email",
            password = "Password1!"
        });

        await ApiAssert.HasValidationErrorAsync(response, "Email");
    }

    [Fact]
    public async Task Signup_ShortPassword_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Good Hospital",
            email = "owner@test.com",
            password = "short"
        });

        await ApiAssert.HasValidationErrorAsync(response, "Password");
    }

    [Fact]
    public async Task Signup_DuplicateEmailInDb_ReturnsConflictAndCallsNoKeycloak()
    {
        await using (var db = DbAssert.CreateContext(_database))
        {
            await TestData.SeedHospitalAsync(db, email: "taken@test.com");
        }

        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Another Hospital",
            email = "taken@test.com",
            password = "Password1!"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ACCOUNT_EXISTS");
        Assert.Equal(1, await DbAssert.CountAsync<Hospital>(_database));
        Assert.Empty(_factory.KeycloakState.Requests);
    }

    [Fact]
    public async Task Signup_KeycloakConflict_ReturnsConflictAndRemovesHospitalRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            KeycloakState = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/protocol/openid-connect/token"))
                    return Task.FromResult(FakeKeycloakHandler.Json(HttpStatusCode.OK, new { access_token = "t" }));
                if (req.Method == HttpMethod.Post && path.EndsWith("/users"))
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }}
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Good Hospital",
            email = "new@test.com",
            password = "Password1!"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ACCOUNT_EXISTS");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
    }

    [Fact]
    public async Task Signup_KeycloakWeakPassword_ReturnsBadRequestAndRemovesHospitalRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            KeycloakState = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/protocol/openid-connect/token"))
                    return Task.FromResult(FakeKeycloakHandler.Json(HttpStatusCode.OK, new { access_token = "t" }));
                if (req.Method == HttpMethod.Post && path.EndsWith("/users"))
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }}
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Good Hospital",
            email = "new@test.com",
            password = "Password1!"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "WEAK_PASSWORD");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
    }

    [Fact]
    public async Task Signup_KeycloakUnavailable_Returns503AndRemovesHospitalRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            KeycloakState = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/protocol/openid-connect/token"))
                    return Task.FromResult(FakeKeycloakHandler.Json(HttpStatusCode.OK, new { access_token = "t" }));
                if (req.Method == HttpMethod.Post && path.EndsWith("/users"))
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }}
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Good Hospital",
            email = "new@test.com",
            password = "Password1!"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.ServiceUnavailable, "SIGNUP_UNAVAILABLE");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
    }

    [Fact]
    public async Task RiderSignup_Disabled_ReturnsNotFoundAndNoKeycloakCall()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/rider-signup", new
        {
            displayName = "Test Rider",
            email = "rider@test.com",
            password = "Password1!",
            phoneNumber = "08012345678"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "RIDER_SIGNUP_DISABLED");
        Assert.Empty(_factory.KeycloakState.Requests);
    }

    [Fact]
    public async Task RiderSignup_DuplicatePhoneInDb_ReturnsConflictWithoutKeycloakCall()
    {
        await using (var db = DbAssert.CreateContext(_database))
        {
            var riderSub = Guid.NewGuid();
            await TestData.SeedRiderAsync(db, riderSub, phoneNumber: "08011111111");
        }

        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?> { ["Demo:AllowRiderSignup"] = "true" }
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/rider-signup", new
        {
            displayName = "New Rider",
            email = "newrider@test.com",
            password = "Password1!",
            phoneNumber = "08011111111"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "PHONE_NUMBER_ALREADY_REGISTERED");
        Assert.Empty(factory.KeycloakState.Requests);
    }

    [Fact]
    public async Task RiderSignup_DuplicateEmailInDb_ReturnsAccountExistsAndDeletesKeycloakUser()
    {
        await using (var db = DbAssert.CreateContext(_database))
        {
            var riderSub = Guid.NewGuid();
            await TestData.SeedRiderAsync(db, riderSub, email: "taken@test.com", phoneNumber: "08011111111");
        }

        var deleteCalled = 0;
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?> { ["Demo:AllowRiderSignup"] = "true" },
            KeycloakState = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/protocol/openid-connect/token"))
                    return Task.FromResult(FakeKeycloakHandler.Json(HttpStatusCode.OK, new { access_token = "t" }));
                if (req.Method == HttpMethod.Post && path.EndsWith("/users"))
                {
                    var response = new HttpResponseMessage(HttpStatusCode.Created);
                    response.Headers.Location = new Uri("https://keycloak.test/admin/realms/pulse/users/aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
                    return Task.FromResult(response);
                }
                if (req.Method == HttpMethod.Delete)
                {
                    Interlocked.Increment(ref deleteCalled);
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
                }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }}
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/rider-signup", new
        {
            displayName = "Taken Rider",
            email = "taken@test.com",
            password = "Password1!",
            phoneNumber = "08022222222"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ACCOUNT_EXISTS");
        Assert.Equal(1, await DbAssert.CountAsync<Pulse.Dispatch.Rider>(_database));
        Assert.True(deleteCalled >= 1);
    }

    [Fact]
    public async Task RiderSignup_ShortPhone_ReturnsValidationError()
    {
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?> { ["Demo:AllowRiderSignup"] = "true" }
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/rider-signup", new
        {
            displayName = "Test Rider",
            email = "rider@test.com",
            password = "Password1!",
            phoneNumber = "123"
        });

        await ApiAssert.HasValidationErrorAsync(response, "PhoneNumber");
    }

    [Fact]
    public async Task Signup_WhitespaceHospitalName_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "   ",
            email = "owner@test.com",
            password = "Password1!"
        });

        await ApiAssert.HasValidationErrorAsync(response, "HospitalName");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
        Assert.Empty(_factory.KeycloakState.Requests);
    }

    [Fact]
    public async Task Signup_HospitalNameTooLong_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = new string('A', 201),
            email = "owner@test.com",
            password = "Password1!"
        });

        await ApiAssert.HasValidationErrorAsync(response, "HospitalName");
    }

    [Fact]
    public async Task Signup_PasswordTooShort_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Good Hospital",
            email = "owner@test.com",
            password = "Pass1!A"
        });

        await ApiAssert.HasValidationErrorAsync(response, "Password");
    }

    [Fact]
    public async Task Signup_EmailTooLong_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();
        var email = $"{new string('a', 250)}@example.com";

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Good Hospital",
            email,
            password = "Password1!"
        });

        await ApiAssert.HasValidationErrorAsync(response, "Email");
    }

    [Fact]
    public async Task RiderSignup_WhitespacePhoneNumber_ReturnsValidationError()
    {
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?> { ["Demo:AllowRiderSignup"] = "true" }
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/rider-signup", new
        {
            displayName = "Test Rider",
            email = "rider@test.com",
            password = "Password1!",
            phoneNumber = "       "
        });

        await ApiAssert.HasValidationErrorAsync(response, "PhoneNumber");
    }

    [Fact]
    public async Task RiderSignup_PhoneNumberTooLong_ReturnsValidationError()
    {
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?> { ["Demo:AllowRiderSignup"] = "true" }
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/rider-signup", new
        {
            displayName = "Test Rider",
            email = "rider@test.com",
            password = "Password1!",
            phoneNumber = new string('1', 33)
        });

        await ApiAssert.HasValidationErrorAsync(response, "PhoneNumber");
    }

    [Fact]
    public async Task RiderSignup_KeycloakConflict_ReturnsConflictAndNoRiderRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?> { ["Demo:AllowRiderSignup"] = "true" },
            KeycloakState = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/protocol/openid-connect/token"))
                    return Task.FromResult(FakeKeycloakHandler.Json(HttpStatusCode.OK, new { access_token = "t" }));
                if (req.Method == HttpMethod.Post && path.EndsWith("/users"))
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }}
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/rider-signup", new
        {
            displayName = "Test Rider",
            email = "rider@test.com",
            password = "Password1!",
            phoneNumber = "08012345678"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ACCOUNT_EXISTS");
        Assert.Equal(0, await DbAssert.CountAsync<Pulse.Dispatch.Rider>(_database));
    }

    [Fact]
    public async Task RiderSignup_KeycloakUnavailable_Returns503AndNoRiderRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?> { ["Demo:AllowRiderSignup"] = "true" },
            KeycloakState = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/protocol/openid-connect/token"))
                    return Task.FromResult(FakeKeycloakHandler.Json(HttpStatusCode.OK, new { access_token = "t" }));
                if (req.Method == HttpMethod.Post && path.EndsWith("/users"))
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }}
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/rider-signup", new
        {
            displayName = "Test Rider",
            email = "rider@test.com",
            password = "Password1!",
            phoneNumber = "08012345678"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.ServiceUnavailable, "SIGNUP_UNAVAILABLE");
        Assert.Equal(0, await DbAssert.CountAsync<Pulse.Dispatch.Rider>(_database));
    }
}
