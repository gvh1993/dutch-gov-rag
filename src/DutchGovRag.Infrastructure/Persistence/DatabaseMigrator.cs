using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>Brings the database to the current schema.</summary>
internal static class DatabaseMigrator
{
    /// <summary>For one migration, or for the wait until another instance is ready. The default of 30 seconds is too short for a large table.</summary>
    private static readonly TimeSpan MaximumDuration = TimeSpan.FromMinutes(10);

    public static async Task MigrateAsync(RagDbContext context, CancellationToken cancellationToken)
    {
        // One instance at a time. The lock of Entity Framework Core is not enough: it is free for a moment between two
        // migrations, and then another instance can run the second one too. This lock belongs to the connection, so that stays open.
        await context.Database.OpenConnectionAsync(cancellationToken);
        context.Database.SetCommandTimeout(MaximumDuration);
        await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_lock(1)", cancellationToken);
        try
        {
            await context.Database.MigrateAsync(cancellationToken);
            // The connection can be older than the type for vectors, when another instance has just made that.
            await ((NpgsqlConnection)context.Database.GetDbConnection()).ReloadTypesAsync(cancellationToken);
        }
        finally
        {
            await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock(1)", CancellationToken.None);
            await context.Database.CloseConnectionAsync();
        }
    }
}
