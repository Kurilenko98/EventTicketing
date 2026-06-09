using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicketing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCheckConstraintsForStatusEnums : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_Ticket_Status",
                schema: "public",
                table: "Tickets",
                sql: "\"Status\" IN ('Active', 'Used', 'Refunded')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Booking_Status",
                schema: "public",
                table: "Bookings",
                sql: "\"Status\" IN ('Pending', 'Confirmed', 'Cancelled', 'Expired')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Ticket_Status",
                schema: "public",
                table: "Tickets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Booking_Status",
                schema: "public",
                table: "Bookings");
        }
    }
}
