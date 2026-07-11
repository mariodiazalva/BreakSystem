using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BreakSystem.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddEventoCalendarioColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF COL_LENGTH('dbo.EventosCalendario', 'Color') IS NULL
                BEGIN
                    ALTER TABLE [EventosCalendario]
                        ADD [Color] varchar(7) NOT NULL
                            CONSTRAINT [DF_EventosCalendario_Color] DEFAULT '#7c3aed';
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Color",
                table: "EventosCalendario");
        }
    }
}
