using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Stitch.Migrations
{
    /// <inheritdoc />
    public partial class DemoKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DemoKey",
                table: "Listings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DemoKey",
                table: "Contests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DemoKey",
                table: "AspNetUsers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Listings_DemoKey",
                table: "Listings",
                column: "DemoKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Contests_DemoKey",
                table: "Contests",
                column: "DemoKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_DemoKey",
                table: "AspNetUsers",
                column: "DemoKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Listings_DemoKey",
                table: "Listings");

            migrationBuilder.DropIndex(
                name: "IX_Contests_DemoKey",
                table: "Contests");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_DemoKey",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "DemoKey",
                table: "Listings");

            migrationBuilder.DropColumn(
                name: "DemoKey",
                table: "Contests");

            migrationBuilder.DropColumn(
                name: "DemoKey",
                table: "AspNetUsers");
        }
    }
}
