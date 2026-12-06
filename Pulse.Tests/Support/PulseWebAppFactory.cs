using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Pulse.Auth;
using Pulse.Notifications;

namespace Pulse.Tests.Support;

public sealed class PulseWebAppFactory : WebApplicationFactory<Program>
{
    public FakeTimeProvider TimeProvider { get; } = new(DateTimeOffset.Parse("2026-11-20T12:00:00Z"));

    public IReadOnlyDictionary<string, string?> ExtraSettings { get; init; } = new Dictionary<string, string?>();

    public FakeKeycloakState KeycloakState { get; init; } = new();

    public FakeResendState ResendState { get; init; } = new();

    public Func<HttpMessageHandler>? KeycloakHandlerFactory { get; init; }

    public Func<HttpMessageHandler>? EmailHandlerFactory { get; init; }

    public string EnvironmentName { get; init; } = "Development";

    public Action<IWebHostBuilder>? ConfigureWebHostAction { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);

        var testConnection = TestConfig.GetTestConnectionString();
        builder.UseSetting("ConnectionStrings:DefaultConnection", testConnection);

        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = testConnection,
                ["Keycloak:Authority"] = "https://keycloak.test/realms/pulse",
                ["Keycloak:Audience"] = "pulse-api",
                ["Keycloak:RequireHttpsMetadata"] = "false",
                ["Keycloak:AdminClientId"] = "test-admin",
                ["Keycloak:AdminClientSecret"] = "test-secret",
                ["Demo:Enabled"] = "false",
                ["Demo:SeedRiders"] = "false",
                ["Demo:AllowRiderSignup"] = "false",
                ["DemoSimulation:Enabled"] = "false",
                ["Dispatch:Enabled"] = "false",
                ["Notifications:Enabled"] = "false",
                ["Email:Enabled"] = "false",
                ["Kafka:Enabled"] = "false",
                ["RateLimiting:Signup:PermitLimit"] = "1000",
                ["RateLimiting:Signup:WindowSeconds"] = "60",
                ["RateLimiting:RiderSignup:PermitLimit"] = "1000",
                ["RateLimiting:RiderSignup:WindowSeconds"] = "60",
                ["RateLimiting:CreateOrder:PermitLimit"] = "1000",
                ["RateLimiting:ReadOrder:PermitLimit"] = "1000",
                ["RateLimiting:CancelOrder:PermitLimit"] = "1000",
                ["RateLimiting:OfferResponse:PermitLimit"] = "1000",
                ["RateLimiting:OfferCurrent:PermitLimit"] = "1000",
                ["RateLimiting:OrderStatus:PermitLimit"] = "1000",
                ["RateLimiting:RiderLocation:PermitLimit"] = "1000",
                ["RateLimiting:RiderHistory:PermitLimit"] = "1000",
                ["RateLimiting:RiderAccountRead:PermitLimit"] = "1000",
                ["RateLimiting:RiderAccountWrite:PermitLimit"] = "1000",
                ["RateLimiting:HospitalSiteRead:PermitLimit"] = "1000",
                ["RateLimiting:HospitalSiteWrite:PermitLimit"] = "1000",
                ["RateLimiting:AdminRead:PermitLimit"] = "1000",
                ["RateLimiting:AdminWrite:PermitLimit"] = "1000",
                ["RateLimiting:Notifications:PermitLimit"] = "1000"
            };

            foreach (var setting in ExtraSettings)
            {
                settings[setting.Key] = setting.Value;
                if (setting.Value is not null)
                {
                    builder.UseSetting(setting.Key, setting.Value);
                }
            }

            config.AddInMemoryCollection(settings);
        });

        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                options.DefaultScheme = TestAuthHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(TimeProvider);

            services.RemoveAll<KeycloakAdminClient>();
            services.AddScoped(sp => new KeycloakAdminClient(
                new HttpClient(KeycloakHandlerFactory?.Invoke() ?? new FakeKeycloakHandler(KeycloakState)),
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<ILogger<KeycloakAdminClient>>()));

            services.RemoveAll<ResendEmailSender>();
            services.AddScoped(sp => new ResendEmailSender(
                new HttpClient(EmailHandlerFactory?.Invoke() ?? new FakeResendHandler(ResendState)),
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailSettings>>(),
                sp.GetRequiredService<ILogger<ResendEmailSender>>()));
        });

        ConfigureWebHostAction?.Invoke(builder);
    }

    public static void Authenticate(HttpClient client, string role, Guid? sub = null, Guid? hospitalId = null, string userName = "test-user")
    {
        client.DefaultRequestHeaders.Remove("X-Test-Authenticated");
        client.DefaultRequestHeaders.Remove("X-Test-Unauthenticated");
        client.DefaultRequestHeaders.Remove("X-Test-Sub");
        client.DefaultRequestHeaders.Remove("X-Test-User");
        client.DefaultRequestHeaders.Remove("X-Test-HospitalId");
        client.DefaultRequestHeaders.Remove("X-Test-Roles");

        client.DefaultRequestHeaders.Add("X-Test-Authenticated", "true");
        client.DefaultRequestHeaders.Add("X-Test-Roles", role);
        client.DefaultRequestHeaders.Add("X-Test-User", userName);

        if (sub is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-Sub", sub.Value.ToString());
        }

        if (hospitalId is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-HospitalId", hospitalId.Value.ToString());
        }
    }
}
