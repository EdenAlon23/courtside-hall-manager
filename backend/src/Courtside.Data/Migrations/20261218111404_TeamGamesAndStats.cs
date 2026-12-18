using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Courtside.Data.Migrations
{
    /// <inheritdoc />
    public partial class TeamGamesAndStats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TeamGames",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlayedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Opponent = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    TeamScore = table.Column<short>(type: "smallint", nullable: true),
                    OpponentScore = table.Column<short>(type: "smallint", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamGames", x => x.Id);
                    table.CheckConstraint("CK_TeamGames_Scores", "(\"TeamScore\" IS NULL OR \"TeamScore\" >= 0) AND (\"OpponentScore\" IS NULL OR \"OpponentScore\" >= 0)");
                    table.ForeignKey(
                        name: "FK_TeamGames_Teams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "Teams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TeamGames_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlayerGameStats",
                columns: table => new
                {
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Minutes = table.Column<short>(type: "smallint", nullable: false),
                    Points = table.Column<short>(type: "smallint", nullable: false),
                    Rebounds = table.Column<short>(type: "smallint", nullable: false),
                    Assists = table.Column<short>(type: "smallint", nullable: false),
                    Steals = table.Column<short>(type: "smallint", nullable: false),
                    Blocks = table.Column<short>(type: "smallint", nullable: false),
                    Turnovers = table.Column<short>(type: "smallint", nullable: false),
                    FieldGoalsMade = table.Column<short>(type: "smallint", nullable: false),
                    FieldGoalsAttempted = table.Column<short>(type: "smallint", nullable: false),
                    ThreePointersMade = table.Column<short>(type: "smallint", nullable: false),
                    ThreePointersAttempted = table.Column<short>(type: "smallint", nullable: false),
                    FreeThrowsMade = table.Column<short>(type: "smallint", nullable: false),
                    FreeThrowsAttempted = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerGameStats", x => new { x.GameId, x.PlayerId });
                    table.CheckConstraint("CK_PlayerGameStats_MadeLeAttempted", "\"FieldGoalsMade\" <= \"FieldGoalsAttempted\" AND \"ThreePointersMade\" <= \"ThreePointersAttempted\" AND \"FreeThrowsMade\" <= \"FreeThrowsAttempted\" AND \"ThreePointersAttempted\" <= \"FieldGoalsAttempted\" AND \"ThreePointersMade\" <= \"FieldGoalsMade\"");
                    table.CheckConstraint("CK_PlayerGameStats_NonNegative", "\"Minutes\" BETWEEN 0 AND 60 AND \"Points\" >= 0 AND \"Rebounds\" >= 0 AND \"Assists\" >= 0 AND \"Steals\" >= 0 AND \"Blocks\" >= 0 AND \"Turnovers\" >= 0 AND \"FieldGoalsMade\" >= 0 AND \"ThreePointersMade\" >= 0 AND \"FreeThrowsMade\" >= 0");
                    table.ForeignKey(
                        name: "FK_PlayerGameStats_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlayerGameStats_TeamGames_GameId",
                        column: x => x.GameId,
                        principalTable: "TeamGames",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerGameStats_PlayerId",
                table: "PlayerGameStats",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamGames_CreatedByUserId",
                table: "TeamGames",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamGames_TeamId_PlayedOn",
                table: "TeamGames",
                columns: new[] { "TeamId", "PlayedOn" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerGameStats");

            migrationBuilder.DropTable(
                name: "TeamGames");
        }
    }
}
