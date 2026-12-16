using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Courtside.Data.Migrations
{
    /// <inheritdoc />
    public partial class HallAddress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "HallSettings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "HallSettings",
                keyColumn: "Id",
                keyValue: 1,
                column: "Address",
                value: "ראשון לציון");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Address",
                table: "HallSettings");
        }
    }
}
