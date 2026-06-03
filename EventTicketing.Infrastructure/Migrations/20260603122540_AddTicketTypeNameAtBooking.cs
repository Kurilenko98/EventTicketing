using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicketing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTicketTypeNameAtBooking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PriceAtBooking",
                schema: "public",
                table: "BookingItems",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "TicketTypeNameAtBooking",
                schema: "public",
                table: "BookingItems",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PriceAtBooking",
                schema: "public",
                table: "BookingItems");

            migrationBuilder.DropColumn(
                name: "TicketTypeNameAtBooking",
                schema: "public",
                table: "BookingItems");
        }
    }
}
