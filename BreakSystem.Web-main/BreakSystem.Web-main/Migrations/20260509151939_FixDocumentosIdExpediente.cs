using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BreakSystem.Web.Migrations
{
    /// <inheritdoc />
    public partial class FixDocumentosIdExpediente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[dbo].[DocumentosPendientesAprobacion]', N'U') IS NOT NULL
                BEGIN
                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'IdExpediente') IS NULL
                    BEGIN
                        ALTER TABLE dbo.DocumentosPendientesAprobacion ADD IdExpediente INT NULL;
                    END

                    /* Si no hay NULLs, se puede endurecer a NOT NULL */
                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'IdExpediente') IS NOT NULL
                       AND NOT EXISTS (SELECT 1 FROM dbo.DocumentosPendientesAprobacion WHERE IdExpediente IS NULL)
                    BEGIN
                        ALTER TABLE dbo.DocumentosPendientesAprobacion ALTER COLUMN IdExpediente INT NOT NULL;
                    END

                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_DocumentosPendientesAprobacion_IdExpediente'
                                   AND object_id = OBJECT_ID('dbo.DocumentosPendientesAprobacion'))
                    BEGIN
                        CREATE NONCLUSTERED INDEX [IX_DocumentosPendientesAprobacion_IdExpediente]
                        ON dbo.DocumentosPendientesAprobacion(IdExpediente);
                    END

                    IF OBJECT_ID(N'[dbo].[Expedientes]', N'U') IS NOT NULL
                       AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_DocumentosPendientesAprobacion_Expedientes')
                    BEGIN
                        ALTER TABLE dbo.DocumentosPendientesAprobacion
                        ADD CONSTRAINT [FK_DocumentosPendientesAprobacion_Expedientes]
                        FOREIGN KEY (IdExpediente) REFERENCES dbo.Expedientes(IdExpediente);
                    END
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Sin rollback automático: migración de compatibilidad sin pérdida de datos.
        }
    }
}
