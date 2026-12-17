using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Stitch.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class ClothingDetailsPg : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DamageLocation",
                schema: "secondstitch",
                table: "Listings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GarmentType",
                schema: "secondstitch",
                table: "Listings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UsableParts",
                schema: "secondstitch",
                table: "Listings",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DamageLocation",
                schema: "secondstitch",
                table: "Listings");

            migrationBuilder.DropColumn(
                name: "GarmentType",
                schema: "secondstitch",
                table: "Listings");

            migrationBuilder.DropColumn(
                name: "UsableParts",
                schema: "secondstitch",
                table: "Listings");
        }
    }
}
