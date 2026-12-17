using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Stitch.Migrations
{
    /// <inheritdoc />
    public partial class ClothingDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DamageLocation",
                table: "Listings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GarmentType",
                table: "Listings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UsableParts",
                table: "Listings",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DamageLocation",
                table: "Listings");

            migrationBuilder.DropColumn(
                name: "GarmentType",
                table: "Listings");

            migrationBuilder.DropColumn(
                name: "UsableParts",
                table: "Listings");
        }
    }
}
