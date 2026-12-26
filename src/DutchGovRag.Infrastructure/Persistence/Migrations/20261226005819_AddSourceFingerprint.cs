using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DutchGovRag.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261226005819_AddSourceFingerprint : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "source_fingerprint",
            table: "documents",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "source_fingerprint",
            table: "documents");
    }
}
