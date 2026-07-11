using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BreakSystem.Web.Migrations
{
    /// <inheritdoc />
    public partial class FixExpedientesTipoExpediente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[dbo].[Expedientes]', N'U') IS NOT NULL
                BEGIN
                    IF COL_LENGTH('dbo.Expedientes', 'IdTipoExpediente') IS NULL
                    BEGIN
                        ALTER TABLE dbo.Expedientes ADD IdTipoExpediente INT NULL;
                    END

                    /* Default a 'Otros' si existe el catálogo */
                    IF OBJECT_ID(N'[dbo].[TiposExpediente]', N'U') IS NOT NULL
                    BEGIN
                        IF COL_LENGTH('dbo.Expedientes', 'IdTipoExpediente') IS NOT NULL
                            EXEC('UPDATE dbo.Expedientes
                                  SET IdTipoExpediente = ISNULL(IdTipoExpediente, (SELECT TOP 1 IdTipoExpediente FROM dbo.TiposExpediente WHERE Nombre = ''Otros''))
                                  WHERE IdTipoExpediente IS NULL;');
                    END

                    IF COL_LENGTH('dbo.Expedientes', 'IdTipoExpediente') IS NOT NULL
                    BEGIN
                        EXEC('IF NOT EXISTS (SELECT 1 FROM dbo.Expedientes WHERE IdTipoExpediente IS NULL)
                              ALTER TABLE dbo.Expedientes ALTER COLUMN IdTipoExpediente INT NOT NULL;');
                    END

                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Expedientes_IdTipoExpediente'
                                   AND object_id = OBJECT_ID('dbo.Expedientes'))
                    BEGIN
                        EXEC('CREATE NONCLUSTERED INDEX [IX_Expedientes_IdTipoExpediente] ON dbo.Expedientes(IdTipoExpediente);');
                    END

                    IF OBJECT_ID(N'[dbo].[TiposExpediente]', N'U') IS NOT NULL
                       AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Expedientes_TiposExpediente')
                    BEGIN
                        EXEC('ALTER TABLE dbo.Expedientes
                              ADD CONSTRAINT [FK_Expedientes_TiposExpediente]
                              FOREIGN KEY (IdTipoExpediente) REFERENCES dbo.TiposExpediente(IdTipoExpediente);');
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
