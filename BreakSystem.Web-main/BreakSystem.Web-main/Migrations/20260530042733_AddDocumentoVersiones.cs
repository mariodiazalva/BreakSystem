using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BreakSystem.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentoVersiones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentoVersiones",
                columns: table => new
                {
                    IdDocumentoVersion = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdExpediente = table.Column<int>(type: "int", nullable: false),
                    IdTipoDocumento = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    NombreArchivo = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: false),
                    RutaArchivo = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: false),
                    CreadoUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    IdUsuario = table.Column<int>(type: "int", nullable: false),
                    IdDocumentoPendiente = table.Column<int>(type: "int", nullable: true),
                    IdDocumento = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentoVersiones", x => x.IdDocumentoVersion);
                    table.ForeignKey(
                        name: "FK_DocumentoVersiones_Expedientes",
                        column: x => x.IdExpediente,
                        principalTable: "Expedientes",
                        principalColumn: "IdExpediente",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DocumentoVersiones_Usuarios",
                        column: x => x.IdUsuario,
                        principalTable: "Usuarios",
                        principalColumn: "IdUsuario");
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoVersiones_IdDocumentoPendiente",
                table: "DocumentoVersiones",
                column: "IdDocumentoPendiente");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoVersiones_IdUsuario",
                table: "DocumentoVersiones",
                column: "IdUsuario");

            migrationBuilder.CreateIndex(
                name: "UQ_DocumentoVersiones_Expediente_Tipo_Version",
                table: "DocumentoVersiones",
                columns: new[] { "IdExpediente", "IdTipoDocumento", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentoVersiones");
        }
    }
}
