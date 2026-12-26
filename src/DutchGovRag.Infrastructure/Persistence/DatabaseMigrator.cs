using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
            await AdoptTablesFromBeforeMigrationsAsync(context, cancellationToken);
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

    /// <summary>
    /// Until ADR 14 the application created the same tables without migrations. In such a database the first migration
    /// would fail, so it is recorded as done. Can be removed when no such database is left.
    /// </summary>
    private static async Task AdoptTablesFromBeforeMigrationsAsync(RagDbContext context, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var tablesExist = await context.Database
            .SqlQuery<bool>($"""SELECT to_regclass('documents') IS NOT NULL AND to_regclass('chunks') IS NOT NULL AS "Value" """)
            .SingleAsync(cancellationToken);
        if (!tablesExist || (await context.Database.GetAppliedMigrationsAsync(cancellationToken)).Any())
        {
            return;
        }

        // A table that was once renamed from law_chunks still has the old names here. Later migrations expect the new ones.
        await context.Database.ExecuteSqlAsync($"""
            DO $rename$
            BEGIN
                IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'chunks'::regclass AND conname = 'law_chunks_pkey') THEN
                    ALTER TABLE chunks RENAME CONSTRAINT law_chunks_pkey TO chunks_pkey;
                    ALTER SEQUENCE law_chunks_id_seq RENAME TO chunks_id_seq;
                END IF;
            END
            $rename$
            """, cancellationToken);

        var history = context.GetService<IHistoryRepository>();
        await history.CreateIfNotExistsAsync(cancellationToken);
        var first = new HistoryRow(context.Database.GetMigrations().First(), ProductInfo.GetVersion());
        await context.Database.ExecuteSqlRawAsync(history.GetInsertScript(first), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
