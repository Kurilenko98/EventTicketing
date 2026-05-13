using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicketing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOutboxProcessingState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ProcessingStartedAt",
                schema: "public",
                table: "OutboxMessages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
    name: "Status",
    schema: "public",
    table: "OutboxMessages",
    type: "character varying(20)",
    maxLength: 20,
    nullable: false,
    defaultValue: "Pending");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProcessingStartedAt",
                schema: "public",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "public",
                table: "OutboxMessages");
        }
    }
}
