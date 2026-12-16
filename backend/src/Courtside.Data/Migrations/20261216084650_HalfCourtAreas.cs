using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Courtside.Data.Migrations
{
    /// <inheritdoc />
    public partial class HalfCourtAreas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "Area",
                table: "RecurringSeries",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<bool>(
                name: "AllowsHalfBooking",
                table: "Courts",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<short>(
                name: "Area",
                table: "Bookings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_RecurringSeries_Area",
                table: "RecurringSeries",
                sql: "\"Area\" IN (0, 1, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bookings_Area",
                table: "Bookings",
                sql: "\"Area\" IN (0, 1, 2)");

            // BR-01 per court area. The area becomes a unit range on a 2-unit court: Full = [0,2), HalfA = [0,1), HalfB = [1,2).
            // Full overlaps both halves and the two halves do not overlap each other, so two teams can share a court side by side
            // while a full-court booking still blocks everything. Same half-open time range and Cancelled (3) exemption as before.
            migrationBuilder.Sql("""
                ALTER TABLE "Bookings" DROP CONSTRAINT "EX_Bookings_NoOverlap";
                ALTER TABLE "Bookings" ADD CONSTRAINT "EX_Bookings_NoOverlap"
                EXCLUDE USING gist (
                    "CourtId" WITH =,
                    int4range(CASE WHEN "Area" = 2 THEN 1 ELSE 0 END, CASE WHEN "Area" = 1 THEN 1 ELSE 2 END) WITH &&,
                    tstzrange("StartUtc", "EndUtc", '[)') WITH &&)
                WHERE ("Status" <> 3);
                """);

            // The demo's third court is already a half court ("חצי מגרש"), so it cannot be split again.
            migrationBuilder.Sql("""UPDATE "Courts" SET "AllowsHalfBooking" = false WHERE "Description" LIKE 'חצי מגרש%';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Back to one booking per court and time. Fails (on purpose) if two halves are booked at the same time.
            migrationBuilder.Sql("""
                ALTER TABLE "Bookings" DROP CONSTRAINT "EX_Bookings_NoOverlap";
                ALTER TABLE "Bookings" ADD CONSTRAINT "EX_Bookings_NoOverlap"
                EXCLUDE USING gist ("CourtId" WITH =, tstzrange("StartUtc", "EndUtc", '[)') WITH &&)
                WHERE ("Status" <> 3);
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_RecurringSeries_Area",
                table: "RecurringSeries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bookings_Area",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "Area",
                table: "RecurringSeries");

            migrationBuilder.DropColumn(
                name: "AllowsHalfBooking",
                table: "Courts");

            migrationBuilder.DropColumn(
                name: "Area",
                table: "Bookings");
        }
    }
}
