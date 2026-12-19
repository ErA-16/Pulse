using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.UserSecrets;
using Npgsql;

namespace Pulse.Tests.Support;

internal static class TestConfig
{
    public static string GetTestConnectionString()
    {
        var secretsId = typeof(Program).Assembly.GetCustomAttribute<UserSecretsIdAttribute>()?.UserSecretsId
            ?? throw new InvalidOperationException("The API project has no UserSecretsId.");

        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(secretsId)
            .Build();

        var testConnection = configuration["ConnectionStrings:DevConnection"];
        var devConnection = configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(testConnection) || string.IsNullOrWhiteSpace(devConnection))
        {
            var secretsPath = GetSecretsPath(secretsId);
            if (File.Exists(secretsPath))
            {
                var raw = File.ReadAllText(secretsPath);
                testConnection ??= ReadSecretValue(raw, "ConnectionStrings:DevConnection");
                devConnection ??= ReadSecretValue(raw, "ConnectionStrings:DefaultConnection");
            }
        }

        if (string.IsNullOrWhiteSpace(testConnection))
        {
            throw new InvalidOperationException("ConnectionStrings:DevConnection is missing from user secrets.");
        }

        if (string.IsNullOrWhiteSpace(devConnection))
        {
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing from user secrets.");
        }

        var testBuilder = new NpgsqlConnectionStringBuilder(testConnection);
        var devBuilder = new NpgsqlConnectionStringBuilder(devConnection);

        if (string.Equals(testBuilder.Host, devBuilder.Host, StringComparison.OrdinalIgnoreCase)
            && string.Equals(testBuilder.Database, devBuilder.Database, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The test database must not be the same host and database as the dev connection.");
        }

        return testBuilder.ConnectionString;
    }

    private static string GetSecretsPath(string secretsId)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "Microsoft", "UserSecrets", secretsId, "secrets.json");
    }

    private static string? ReadSecretValue(string raw, string key)
    {
        var pattern = $"\"{Regex.Escape(key)}\"\\s*:\\s*\"([^\"]*)\"";
        var match = Regex.Match(raw, pattern);
        return match.Success ? match.Groups[1].Value : null;
    }
}
