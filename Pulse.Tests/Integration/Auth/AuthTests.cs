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
        Assert.Empty(_factory.Auth0State.Requests);
    }

    [Fact]
    public async Task Signup_ShortName_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "A",
            email = "a@b.com",
            password = "Valid!Password1"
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
            password = "Valid!Password1"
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
    public async Task Signup_DuplicateEmailInDb_ReturnsConflictAndCallsNoAuth0()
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
            password = "Valid!Password1"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ACCOUNT_EXISTS");
        Assert.Equal(1, await DbAssert.CountAsync<Hospital>(_database));
        Assert.Empty(_factory.Auth0State.Requests);
    }

    [Fact]
    public async Task Signup_Auth0Conflict_ReturnsConflictAndRemovesHospitalRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            Auth0State = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/oauth/token"))
                    return Task.FromResult(FakeAuth0Handler.Json(HttpStatusCode.OK, new { access_token = "t" }));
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
            password = "Valid!Password1"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ACCOUNT_EXISTS");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
    }

    [Fact]
    public async Task Signup_Auth0WeakPassword_ReturnsBadRequestAndRemovesHospitalRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            Auth0State = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/oauth/token"))
                    return Task.FromResult(FakeAuth0Handler.Json(HttpStatusCode.OK, new { access_token = "t" }));
                if (req.Method == HttpMethod.Post && path.EndsWith("/users"))
                    return Task.FromResult(FakeAuth0Handler.Json(
                        HttpStatusCode.BadRequest,
                        new { message = "PasswordStrengthError: Password is too weak" }));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }}
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Good Hospital",
            email = "new@test.com",
            password = "Valid!Password1"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "WEAK_PASSWORD");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
    }

    [Fact]
    public async Task Signup_Auth0BadRequestWithoutPasswordError_Returns503AndRemovesHospitalRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            Auth0State = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/oauth/token"))
                    return Task.FromResult(FakeAuth0Handler.Json(HttpStatusCode.OK, new { access_token = "t" }));
                if (req.Method == HttpMethod.Post && path.EndsWith("/users"))
                    return Task.FromResult(FakeAuth0Handler.Json(
                        HttpStatusCode.BadRequest,
                        new { message = "The connection does not exist." }));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }}
        };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Good Hospital",
            email = "new@test.com",
            password = "Valid!Password1"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.ServiceUnavailable, "AUTH_UNAVAILABLE");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
    }

    [Fact]
    public async Task Signup_Auth0Unavailable_Returns503AndRemovesHospitalRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            Auth0State = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/oauth/token"))
                    return Task.FromResult(FakeAuth0Handler.Json(HttpStatusCode.OK, new { access_token = "t" }));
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
            password = "Valid!Password1"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.ServiceUnavailable, "AUTH_UNAVAILABLE");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
    }

    [Fact]
    public async Task RiderSignup_Disabled_ReturnsNotFoundAndNoAuth0Call()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/rider-signup", new
        {
            displayName = "Test Rider",
            email = "rider@test.com",
            password = "Valid!Password1",
            phoneNumber = "08012345678"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "RIDER_SIGNUP_DISABLED");
        Assert.Empty(_factory.Auth0State.Requests);
    }

    [Fact]
    public async Task RiderSignup_DuplicatePhoneInDb_ReturnsConflictWithoutAuth0Call()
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
            password = "Valid!Password1",
            phoneNumber = "08011111111"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "PHONE_NUMBER_ALREADY_REGISTERED");
        Assert.Empty(factory.Auth0State.Requests);
    }

    [Fact]
    public async Task RiderSignup_DuplicateEmailInDb_ReturnsAccountExistsAndDeletesAuth0User()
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
            Auth0State = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/oauth/token"))
                    return Task.FromResult(FakeAuth0Handler.Json(HttpStatusCode.OK, new { access_token = "t" }));
                if (req.Method == HttpMethod.Post && path.EndsWith("/users"))
                {
                    return Task.FromResult(FakeAuth0Handler.Json(
                        HttpStatusCode.Created,
                        new { user_id = "auth0|created-rider" }));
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
            password = "Valid!Password1",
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
            password = "Valid!Password1",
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
            password = "Valid!Password1"
        });

        await ApiAssert.HasValidationErrorAsync(response, "HospitalName");
        Assert.Equal(0, await DbAssert.CountAsync<Hospital>(_database));
        Assert.Empty(_factory.Auth0State.Requests);
    }

    [Fact]
    public async Task Signup_HospitalNameTooLong_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = new string('A', 201),
            email = "owner@test.com",
            password = "Valid!Password1"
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
            password = "Valid!Password"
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
            password = "Valid!Password1"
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
            password = "Valid!Password1",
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
            password = "Valid!Password1",
            phoneNumber = new string('1', 33)
        });

        await ApiAssert.HasValidationErrorAsync(response, "PhoneNumber");
    }

    [Fact]
    public async Task RiderSignup_Auth0Conflict_ReturnsConflictAndNoRiderRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?> { ["Demo:AllowRiderSignup"] = "true" },
            Auth0State = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/oauth/token"))
                    return Task.FromResult(FakeAuth0Handler.Json(HttpStatusCode.OK, new { access_token = "t" }));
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
            password = "Valid!Password1",
            phoneNumber = "08012345678"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ACCOUNT_EXISTS");
        Assert.Equal(0, await DbAssert.CountAsync<Pulse.Dispatch.Rider>(_database));
    }

    [Fact]
    public async Task RiderSignup_Auth0Unavailable_Returns503AndNoRiderRow()
    {
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?> { ["Demo:AllowRiderSignup"] = "true" },
            Auth0State = { Handler = (req, _) =>
            {
                var path = req.RequestUri?.AbsolutePath ?? string.Empty;
                if (req.Method == HttpMethod.Post && path.EndsWith("/oauth/token"))
                    return Task.FromResult(FakeAuth0Handler.Json(HttpStatusCode.OK, new { access_token = "t" }));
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
            password = "Valid!Password1",
            phoneNumber = "08012345678"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.ServiceUnavailable, "AUTH_UNAVAILABLE");
        Assert.Equal(0, await DbAssert.CountAsync<Pulse.Dispatch.Rider>(_database));
    }
}
