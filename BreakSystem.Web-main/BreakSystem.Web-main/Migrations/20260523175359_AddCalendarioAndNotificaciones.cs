using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BreakSystem.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddCalendarioAndNotificaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EventosCalendario",
                columns: table => new
                {
                    IdEvento = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdUsuario = table.Column<int>(type: "int", nullable: false),
                    IdExpediente = table.Column<int>(type: "int", nullable: true),
                    Titulo = table.Column<string>(type: "varchar(120)", unicode: false, maxLength: 120, nullable: false),
                    Descripcion = table.Column<string>(type: "varchar(400)", unicode: false, maxLength: 400, nullable: true),
                    FechaInicio = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FechaFin = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Tipo = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false, defaultValue: "Recordatorio"),
                    Activo = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventosCalendario", x => x.IdEvento);
                    table.ForeignKey(
                        name: "FK_EventosCalendario_Expedientes",
                        column: x => x.IdExpediente,
                        principalTable: "Expedientes",
                        principalColumn: "IdExpediente");
                    table.ForeignKey(
                        name: "FK_EventosCalendario_Usuarios",
                        column: x => x.IdUsuario,
                        principalTable: "Usuarios",
                        principalColumn: "IdUsuario",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Notificaciones",
                columns: table => new
                {
                    IdNotificacion = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdUsuario = table.Column<int>(type: "int", nullable: false),
                    Titulo = table.Column<string>(type: "varchar(120)", unicode: false, maxLength: 120, nullable: false),
                    Mensaje = table.Column<string>(type: "varchar(400)", unicode: false, maxLength: 400, nullable: false),
                    Enlace = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: true),
                    Tipo = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ReferenciaId = table.Column<int>(type: "int", nullable: true),
                    Leida = table.Column<bool>(type: "bit", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notificaciones", x => x.IdNotificacion);
                    table.ForeignKey(
                        name: "FK_Notificaciones_Usuarios",
                        column: x => x.IdUsuario,
                        principalTable: "Usuarios",
                        principalColumn: "IdUsuario",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EventosCalendario_FechaInicio",
                table: "EventosCalendario",
                column: "FechaInicio");

            migrationBuilder.CreateIndex(
                name: "IX_EventosCalendario_IdExpediente",
                table: "EventosCalendario",
                column: "IdExpediente");

            migrationBuilder.CreateIndex(
                name: "IX_EventosCalendario_IdUsuario",
                table: "EventosCalendario",
                column: "IdUsuario");

            migrationBuilder.CreateIndex(
                name: "IX_Notificaciones_Usuario_Leida",
                table: "Notificaciones",
                columns: new[] { "IdUsuario", "Leida" });

            migrationBuilder.CreateIndex(
                name: "IX_Notificaciones_Usuario_Tipo_Ref",
                table: "Notificaciones",
                columns: new[] { "IdUsuario", "Tipo", "ReferenciaId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EventosCalendario");

            migrationBuilder.DropTable(
                name: "Notificaciones");
        }
    }
}
