using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>Brings the database to the current schema.</summary>
internal static class DatabaseMigrator
{
    public static async Task MigrateAsync(RagDbContext context, CancellationToken cancellationToken)
    {
        await AdoptTablesFromBeforeMigrationsAsync(context, cancellationToken);
        await context.Database.MigrateAsync(cancellationToken);
    }

    /// <summary>
    /// Until ADR 14 the application created the same tables without migrations. In such a database the first migration
    /// would fail, so it is recorded as done. Can be removed when no such database is left.
    /// </summary>
    private static async Task AdoptTablesFromBeforeMigrationsAsync(RagDbContext context, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Two instances that start at the same time would otherwise both record the migration, and one would fail.
        await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(1)", cancellationToken);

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
