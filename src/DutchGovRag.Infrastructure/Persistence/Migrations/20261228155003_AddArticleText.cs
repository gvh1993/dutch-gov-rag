using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DutchGovRag.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261228155003_AddArticleText : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "article_text",
            table: "chunks",
            type: "text",
            nullable: true);

        migrationBuilder.Sql("UPDATE chunks SET article_text = text;");

        // The database does not know for sure which parts belong together. Without a fingerprint, the next refresh imports a
        // law again, and that gives every part its whole article (ADR 16).
        migrationBuilder.Sql("UPDATE documents SET source_fingerprint = NULL;");

        // Without a default, so a forgotten value is an error and never an empty source for an answer.
        migrationBuilder.AlterColumn<string>(
            name: "article_text",
            table: "chunks",
            type: "text",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "text",
            oldNullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "article_text",
            table: "chunks");
    }
}
