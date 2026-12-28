using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Pgvector;

#nullable disable

namespace DutchGovRag.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261228120212_AddSearchQuestions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "search_questions",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                chunk_id = table.Column<long>(type: "bigint", nullable: false),
                text = table.Column<string>(type: "text", nullable: false),
                embedding = table.Column<Vector>(type: "vector(1024)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("search_questions_pkey", x => x.id);
                table.ForeignKey(
                    name: "search_questions_chunk_id_fkey",
                    column: x => x.chunk_id,
                    principalTable: "chunks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_search_questions_chunk_id",
            table: "search_questions",
            column: "chunk_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "search_questions");
    }
}
