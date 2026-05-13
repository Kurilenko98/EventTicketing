using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicketing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ChangeInboxToCompositeKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_InboxMessages",
                schema: "public",
                table: "InboxMessages");

            migrationBuilder.RenameColumn(
                name: "MessageType",
                schema: "public",
                table: "InboxMessages",
                newName: "HandlerType");

            migrationBuilder.RenameColumn(
                name: "Id",
                schema: "public",
                table: "InboxMessages",
                newName: "MessageId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_InboxMessages",
                schema: "public",
                table: "InboxMessages",
                columns: new[] { "MessageId", "HandlerType" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_InboxMessages",
                schema: "public",
                table: "InboxMessages");

            migrationBuilder.RenameColumn(
                name: "HandlerType",
                schema: "public",
                table: "InboxMessages",
                newName: "MessageType");

            migrationBuilder.RenameColumn(
                name: "MessageId",
                schema: "public",
                table: "InboxMessages",
                newName: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_InboxMessages",
                schema: "public",
                table: "InboxMessages",
                column: "Id");
        }
    }
}
