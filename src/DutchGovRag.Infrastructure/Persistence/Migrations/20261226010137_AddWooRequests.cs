using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DutchGovRag.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261226010137_AddWooRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "woo_requests",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                received_on = table.Column<DateOnly>(type: "date", nullable: false),
                status = table.Column<string>(type: "text", nullable: false),
                applicant = table.Column<string>(type: "text", nullable: true),
                requested_information = table.Column<string[]>(type: "text[]", nullable: false),
                period = table.Column<string>(type: "text", nullable: true),
                model = table.Column<string>(type: "text", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                mail_body = table.Column<string>(type: "text", nullable: false),
                mail_sender = table.Column<string>(type: "text", nullable: false),
                mail_subject = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("woo_requests_pkey", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "woo_request_log",
            columns: table => new
            {
                number = table.Column<int>(type: "integer", nullable: false),
                request_id = table.Column<Guid>(type: "uuid", nullable: false),
                at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                action = table.Column<string>(type: "text", nullable: false),
                field = table.Column<string>(type: "text", nullable: true),
                old_value = table.Column<string>(type: "text", nullable: true),
                new_value = table.Column<string>(type: "text", nullable: true),
                reason = table.Column<string>(type: "text", nullable: true),
                employee_id = table.Column<string>(type: "text", nullable: false),
                employee_name = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("woo_request_log_pkey", x => new { x.request_id, x.number });
                table.ForeignKey(
                    name: "woo_request_log_request_id_fkey",
                    column: x => x.request_id,
                    principalTable: "woo_requests",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "woo_request_problems",
            columns: table => new
            {
                field = table.Column<string>(type: "text", nullable: false),
                reason = table.Column<string>(type: "text", nullable: false),
                request_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("woo_request_problems_pkey", x => new { x.request_id, x.field, x.reason });
                table.ForeignKey(
                    name: "woo_request_problems_request_id_fkey",
                    column: x => x.request_id,
                    principalTable: "woo_requests",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "woo_request_log");

        migrationBuilder.DropTable(
            name: "woo_request_problems");

        migrationBuilder.DropTable(
            name: "woo_requests");
    }
}
