using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Northwind.Data.Migrations
{
    /// <inheritdoc />
    public partial class PackagePlatformBasePrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PackageAndroidPriceToman",
                schema: "dbo",
                table: "Categories",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PackageIosPriceToman",
                schema: "dbo",
                table: "Categories",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PackageWebPriceToman",
                schema: "dbo",
                table: "Categories",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PackageAndroidPriceToman",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "PackageIosPriceToman",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "PackageWebPriceToman",
                schema: "dbo",
                table: "Categories");
        }
    }
}
