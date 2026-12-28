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

        // Laws are only imported again when their text changes, so put the parts of their long articles together here. The
        // heading ends at the first empty line, and only the first part keeps it. An article of 2,000 characters or less
        // has no parts: when such texts have the same citation, they are different articles.
        migrationBuilder.Sql("""
            UPDATE chunks
            SET article_text = article.text
            FROM (
                SELECT
                    document_id, citation, source,
                    string_agg(CASE WHEN number = 1 THEN text ELSE substring(text FROM position(E'\n\n' IN text) + 2) END, E'\n' ORDER BY id) AS text
                FROM (SELECT *, row_number() OVER (PARTITION BY document_id, citation, source ORDER BY id) AS number FROM chunks) AS part
                WHERE document_id LIKE 'BWBR%'
                GROUP BY document_id, citation, source
                HAVING count(*) > 1 AND sum(length(text)) > 2000
            ) AS article
            WHERE chunks.document_id = article.document_id AND chunks.citation = article.citation AND chunks.source = article.source;
            """);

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
