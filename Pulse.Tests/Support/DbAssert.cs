using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pulse.Data;

namespace Pulse.Tests.Support;

public static class DbAssert
{
    public static AppDbContext CreateContext(DatabaseFixture database)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(database.ConnectionString)
            .Options;

        return new AppDbContext(options);
    }

    public static async Task<int> CountAsync<T>(DatabaseFixture database, System.Linq.Expressions.Expression<Func<T, bool>>? predicate = null)
        where T : class
    {
        await using var db = CreateContext(database);
        IQueryable<T> query = db.Set<T>();
        if (predicate is not null)
        {
            query = query.Where(predicate);
        }

        return await query.CountAsync();
    }

    public static async Task<T?> FindAsync<T>(DatabaseFixture database, params object[] keyValues)
        where T : class
    {
        await using var db = CreateContext(database);
        return await db.Set<T>().FindAsync(keyValues);
    }

    public static async Task<PostgresException> ThrowsConstraintAsync(DatabaseFixture database, Func<AppDbContext, Task> action)
    {
        await using var db = CreateContext(database);
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => action(db));
        var pg = Assert.IsType<PostgresException>(ex.InnerException);
        return pg;
    }
}
