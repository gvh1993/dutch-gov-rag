using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>Only for the command <c>dotnet ef</c>, which makes migrations without starting the application or a database.</summary>
internal sealed class RagDbContextDesignFactory : IDesignTimeDbContextFactory<RagDbContext>
{
    public RagDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<RagDbContext>().UseNpgsql("Host=unused", npgsql => npgsql.UseVector()).Options);
}
