using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pulse.Data;
using Respawn;
using Respawn.Graph;

namespace Pulse.Tests.Support;

public sealed class DatabaseFixture : IAsyncLifetime
{
    private Respawner? _respawner;

    public string ConnectionString { get; } = TestConfig.GetTestConnectionString();

    public async Task InitializeAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "DROP SCHEMA IF EXISTS public CASCADE; CREATE SCHEMA public;";
            await command.ExecuteNonQueryAsync();
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using (var context = new AppDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"]
        });
    }

    public async Task ResetAsync()
    {
        if (_respawner is null)
        {
            throw new InvalidOperationException("The database fixture is not initialized.");
        }

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();

        await using (var disable = connection.CreateCommand())
        {
            disable.CommandText = """
                ALTER TABLE audit_events DISABLE TRIGGER audit_events_no_update_delete;
                ALTER TABLE audit_events DISABLE TRIGGER audit_events_no_truncate;
                """;
            await disable.ExecuteNonQueryAsync();
        }

        try
        {
            await _respawner.ResetAsync(connection);
        }
        finally
        {
            await using var enable = connection.CreateCommand();
            enable.CommandText = """
                ALTER TABLE audit_events ENABLE TRIGGER audit_events_no_update_delete;
                ALTER TABLE audit_events ENABLE TRIGGER audit_events_no_truncate;
                """;
            await enable.ExecuteNonQueryAsync();
        }

        await SeedDefaultPricingRuleAsync(connection);
    }

    private static async Task SeedDefaultPricingRuleAsync(NpgsqlConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO pricing_rules (
                "Version",
                "EffectiveFrom",
                "BaseFeeNgn",
                "FeePerKmNgn",
                "RoutineMultiplier",
                "UrgentMultiplier",
                "StatMultiplier",
                "RoutineDeadlineMinutes",
                "UrgentDeadlineMinutes",
                "StatDeadlineMinutes",
                "TemperatureMinC",
                "TemperatureMaxC",
                "CreatedAt",
                "CreatedBy")
            VALUES (
                1,
                '2026-01-01T00:00:00Z',
                2000,
                250,
                1.0,
                1.5,
                2.0,
                1440,
                240,
                90,
                2.0,
                8.0,
                '2026-01-01T00:00:00Z',
                'system')
            ON CONFLICT ("Version") DO NOTHING;
            """;
        await command.ExecuteNonQueryAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

[CollectionDefinition("Database", DisableParallelization = true)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>;
