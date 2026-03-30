using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicketing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTicketsToBooking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BookingId1",
                table: "Tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_BookingId1",
                table: "Tickets",
                column: "BookingId1");

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_Bookings_BookingId1",
                table: "Tickets",
                column: "BookingId1",
                principalTable: "Bookings",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_Bookings_BookingId1",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_BookingId1",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "BookingId1",
                table: "Tickets");
        }
    }
}
