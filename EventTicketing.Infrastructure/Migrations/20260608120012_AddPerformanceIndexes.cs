using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicketing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_Status_RetryCount",
                schema: "public",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_ExpiresAt",
                schema: "public",
                table: "Bookings");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_Status",
                schema: "public",
                table: "Bookings");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_PendingOrdered",
                schema: "public",
                table: "OutboxMessages",
                column: "CreatedAt",
                filter: "\"Status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_PendingExpiry",
                schema: "public",
                table: "Bookings",
                column: "ExpiresAt",
                filter: "\"Status\" = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_PendingOrdered",
                schema: "public",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_PendingExpiry",
                schema: "public",
                table: "Bookings");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Status_RetryCount",
                schema: "public",
                table: "OutboxMessages",
                columns: new[] { "Status", "RetryCount" });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_ExpiresAt",
                schema: "public",
                table: "Bookings",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_Status",
                schema: "public",
                table: "Bookings",
                column: "Status");
        }
    }
}
