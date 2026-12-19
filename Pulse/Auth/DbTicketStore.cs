using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulse.Data;

namespace Pulse.Auth;

public sealed class DbTicketStore(
    IServiceScopeFactory scopeFactory,
    IOptions<AuthSessionSettings> settings,
    TimeProvider timeProvider,
    ILogger<DbTicketStore> logger) : ITicketStore
{
    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var now = timeProvider.GetUtcNow();
        var key = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var session = new AuthSession
        {
            Id = Hash(key),
            Subject = Subject(ticket.Principal),
            Ticket = TicketSerializer.Default.Serialize(ticket),
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now.AddDays(settings.Value.AbsoluteTimeoutDays)
        };

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AuthSessions.Add(session);
        await db.SaveChangesAsync();
        return key;
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        var now = timeProvider.GetUtcNow();
        var ticketBytes = TicketSerializer.Default.Serialize(ticket);

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.AuthSessions
            .Where(session => session.Id == Hash(key) && session.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(session => session.LastSeenAt, now)
                .SetProperty(session => session.Ticket, ticketBytes));
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var now = timeProvider.GetUtcNow();

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.AuthSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == Hash(key));

        if (session is null
            || session.ExpiresAt <= now
            || session.LastSeenAt.AddMinutes(settings.Value.IdleTimeoutMinutes) <= now)
        {
            return null;
        }

        try
        {
            return TicketSerializer.Default.Deserialize(session.Ticket);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not read a stored auth session.");
            return null;
        }
    }

    public async Task RemoveAsync(string key)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.AuthSessions
            .Where(session => session.Id == Hash(key))
            .ExecuteDeleteAsync();
    }

    private static string Subject(ClaimsPrincipal principal)
    {
        return principal.FindFirstValue("pulse_user_id")
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub")
            ?? "unknown";
    }

    private static string Hash(string key)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }
}
