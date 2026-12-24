using AwesomeAssertions;
using DutchGovRag.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DutchGovRag.UnitTests;

public class MigrationTests
{
    /// <summary>Otherwise a forgotten migration only shows up when a query fails.</summary>
    [Test]
    public void Migrations_GivenCurrentModel_ShouldBeComplete()
    {
        using var context = new RagDbContextDesignFactory().CreateDbContext([]);

        context.Database.HasPendingModelChanges().Should().BeFalse("run `dotnet ef migrations add` after a change of the model");
    }
}
