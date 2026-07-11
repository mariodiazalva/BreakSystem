using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BreakSystem.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddExpedienteDescripcion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Descripcion",
                table: "Expedientes",
                type: "varchar(800)",
                unicode: false,
                maxLength: 800,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Descripcion",
                table: "Expedientes");
        }
    }
}
