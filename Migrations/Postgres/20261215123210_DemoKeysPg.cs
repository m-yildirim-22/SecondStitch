using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Stitch.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class DemoKeysPg : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DemoKey",
                schema: "secondstitch",
                table: "Listings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DemoKey",
                schema: "secondstitch",
                table: "Contests",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DemoKey",
                schema: "secondstitch",
                table: "AspNetUsers",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Listings_DemoKey",
                schema: "secondstitch",
                table: "Listings",
                column: "DemoKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Contests_DemoKey",
                schema: "secondstitch",
                table: "Contests",
                column: "DemoKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_DemoKey",
                schema: "secondstitch",
                table: "AspNetUsers",
                column: "DemoKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Listings_DemoKey",
                schema: "secondstitch",
                table: "Listings");

            migrationBuilder.DropIndex(
                name: "IX_Contests_DemoKey",
                schema: "secondstitch",
                table: "Contests");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_DemoKey",
                schema: "secondstitch",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "DemoKey",
                schema: "secondstitch",
                table: "Listings");

            migrationBuilder.DropColumn(
                name: "DemoKey",
                schema: "secondstitch",
                table: "Contests");

            migrationBuilder.DropColumn(
                name: "DemoKey",
                schema: "secondstitch",
                table: "AspNetUsers");
        }
    }
}
