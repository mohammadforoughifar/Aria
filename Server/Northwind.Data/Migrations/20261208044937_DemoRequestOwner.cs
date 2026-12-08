using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class DemoRequestOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                schema: "dbo",
                table: "DemoRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DemoRequests_User_Date",
                schema: "dbo",
                table: "DemoRequests",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_DemoRequests_Users_UserId",
                schema: "dbo",
                table: "DemoRequests",
                column: "UserId",
                principalSchema: "dbo",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DemoRequests_Users_UserId",
                schema: "dbo",
                table: "DemoRequests");

            migrationBuilder.DropIndex(
                name: "IX_DemoRequests_User_Date",
                schema: "dbo",
                table: "DemoRequests");

            migrationBuilder.DropColumn(
                name: "UserId",
                schema: "dbo",
                table: "DemoRequests");
        }
    }
}
