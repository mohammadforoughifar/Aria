using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class CartLineCloudUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CartItems_Session_Plan_User",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.CreateIndex(
                name: "UX_CartItems_Session_Plan_User_Cloud",
                schema: "dbo",
                table: "CartItems",
                columns: new[] { "SessionKey", "PlanId", "UserId", "CloudMonths" },
                unique: true,
                filter: "[UserId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CartItems_Session_Plan_User_Cloud",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.CreateIndex(
                name: "UX_CartItems_Session_Plan_User",
                schema: "dbo",
                table: "CartItems",
                columns: new[] { "SessionKey", "PlanId", "UserId" },
                unique: true,
                filter: "[UserId] IS NOT NULL");
        }
    }
}
