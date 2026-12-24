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
        var tablesExist = await context.Database
            .SqlQuery<bool>($"""SELECT to_regclass('documents') IS NOT NULL AND to_regclass('chunks') IS NOT NULL AS "Value" """)
            .SingleAsync(cancellationToken);
        if (!tablesExist || (await context.Database.GetAppliedMigrationsAsync(cancellationToken)).Any())
        {
            return;
        }

        var history = context.GetService<IHistoryRepository>();
        await history.CreateIfNotExistsAsync(cancellationToken);
        var first = new HistoryRow(context.Database.GetMigrations().First(), ProductInfo.GetVersion());
        await context.Database.ExecuteSqlRawAsync(history.GetInsertScript(first), cancellationToken);
    }
}
