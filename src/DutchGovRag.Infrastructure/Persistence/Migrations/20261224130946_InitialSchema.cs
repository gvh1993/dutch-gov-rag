using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Pgvector;

#nullable disable

namespace DutchGovRag.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224130946_InitialSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:vector", ",,");

        migrationBuilder.CreateTable(
            name: "documents",
            columns: table => new
            {
                id = table.Column<string>(type: "text", nullable: false),
                reader_groups = table.Column<string[]>(type: "text[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("documents_pkey", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "chunks",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                document_id = table.Column<string>(type: "text", nullable: false),
                citation = table.Column<string>(type: "text", nullable: false),
                text = table.Column<string>(type: "text", nullable: false),
                source = table.Column<string>(type: "text", nullable: false),
                embedding = table.Column<Vector>(type: "vector(1024)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("chunks_pkey", x => x.id);
                table.ForeignKey(
                    name: "chunks_document_id_fkey",
                    column: x => x.document_id,
                    principalTable: "documents",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_chunks_document_id",
            table: "chunks",
            column: "document_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "chunks");

        migrationBuilder.DropTable(
            name: "documents");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:vector", ",,");
    }
}
