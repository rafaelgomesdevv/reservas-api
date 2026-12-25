using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reservations.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PreventOverlaps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

            // Periods are [start, end), so back-to-back reservations are allowed.
            // Cancelled reservations do not hold the table.
            migrationBuilder.Sql(
                """
                ALTER TABLE "Reservations" ADD CONSTRAINT "EX_Reservations_NoOverlap"
                EXCLUDE USING gist ("TableId" WITH =, tstzrange("StartsAt", "EndsAt") WITH &&)
                WHERE ("Status" = 'Confirmed');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""ALTER TABLE "Reservations" DROP CONSTRAINT "EX_Reservations_NoOverlap";""");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");
        }
    }
}
