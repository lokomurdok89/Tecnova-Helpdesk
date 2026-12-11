using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Helpdesk.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTicketCollaboration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsEnabled",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "Users",
                type: "TEXT",
                nullable: false,
                defaultValue: "Requester");

            migrationBuilder.AddColumn<string>(
                name: "SupportUserId",
                table: "Tickets",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AuthorKind",
                table: "Comments",
                type: "TEXT",
                nullable: false,
                defaultValue: "Requester");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_SupportUserId_CreatedAt_Id",
                table: "Tickets",
                columns: new[] { "SupportUserId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_Users_SupportUserId",
                table: "Tickets",
                column: "SupportUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_Users_SupportUserId",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_SupportUserId_CreatedAt_Id",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "IsEnabled",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Role",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SupportUserId",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "AuthorKind",
                table: "Comments");
        }
    }
}
