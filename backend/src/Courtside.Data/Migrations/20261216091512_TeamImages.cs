using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Courtside.Data.Migrations
{
    /// <inheritdoc />
    public partial class TeamImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ImageUpdatedAt",
                table: "Teams",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TeamImages",
                columns: table => new
                {
                    TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                    Content = table.Column<byte[]>(type: "bytea", nullable: false),
                    ContentType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamImages", x => x.TeamId);
                    table.CheckConstraint("CK_TeamImages_ContentType", "\"ContentType\" IN ('image/png', 'image/jpeg', 'image/webp')");
                    table.CheckConstraint("CK_TeamImages_Size", "octet_length(\"Content\") <= 1048576");
                    table.ForeignKey(
                        name: "FK_TeamImages_Teams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "Teams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TeamImages");

            migrationBuilder.DropColumn(
                name: "ImageUpdatedAt",
                table: "Teams");
        }
    }
}
