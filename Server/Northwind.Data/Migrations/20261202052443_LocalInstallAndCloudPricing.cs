using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class LocalInstallAndCloudPricing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "InstallationFeeEnabled",
                schema: "dbo",
                table: "SiteSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "InstallationFeeToman",
                schema: "dbo",
                table: "SiteSettings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CloudAnnualPriceToman",
                schema: "dbo",
                table: "Products",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "CloudEnabled",
                schema: "dbo",
                table: "Products",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "CloudMonthlyPriceToman",
                schema: "dbo",
                table: "Products",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InstallationFeeToman",
                schema: "dbo",
                table: "Orders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "CloudMonths",
                schema: "dbo",
                table: "OrderItems",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "CloudMonths",
                schema: "dbo",
                table: "CartItems",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InstallationFeeEnabled",
                schema: "dbo",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "InstallationFeeToman",
                schema: "dbo",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "CloudAnnualPriceToman",
                schema: "dbo",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CloudEnabled",
                schema: "dbo",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CloudMonthlyPriceToman",
                schema: "dbo",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "InstallationFeeToman",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CloudMonths",
                schema: "dbo",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "CloudMonths",
                schema: "dbo",
                table: "CartItems");
        }
    }
}
