using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BreakSystem.Web.Migrations
{
    /// <inheritdoc />
    public partial class FixDocumentosFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                /* ============================================================
                   Sync incremental schema for DocumentosPendientesAprobacion
                   - NO elimina datos
                   - NO recrea base
                   ============================================================ */

                /* 1) TiposExpediente (catálogo) */
                IF OBJECT_ID(N'[dbo].[TiposExpediente]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [dbo].[TiposExpediente] (
                      [IdTipoExpediente] INT IDENTITY(1,1) NOT NULL,
                      [Nombre]           VARCHAR(100) NOT NULL,
                      [Activo]           BIT NOT NULL CONSTRAINT [DF_TiposExpediente_Activo] DEFAULT (1),
                      CONSTRAINT [PK_TiposExpediente] PRIMARY KEY CLUSTERED ([IdTipoExpediente]),
                      CONSTRAINT [UQ_TiposExpediente_Nombre] UNIQUE ([Nombre])
                    );
                END

                INSERT INTO [dbo].[TiposExpediente] ([Nombre])
                SELECT v.Nombre
                FROM (VALUES
                 ('Divorcio rápido'),
                 ('Divorcio notarial'),
                 ('Divorcio judicial'),
                 ('Separación convencional'),
                 ('Tenencia y alimentos'),
                 ('Liquidación de bienes'),
                 ('Régimen de visitas'),
                 ('Otros')
                ) v(Nombre)
                WHERE NOT EXISTS (SELECT 1 FROM [dbo].[TiposExpediente] te WHERE te.Nombre = v.Nombre);

                /* 2) TiposDocumento: insertar si faltan (sin crear tabla) */
                IF OBJECT_ID(N'[dbo].[TiposDocumento]', N'U') IS NOT NULL
                BEGIN
                    INSERT INTO [dbo].[TiposDocumento] ([Nombre],[EsObligatorio],[Activo])
                    SELECT v.Nombre, 0, 1
                    FROM (VALUES
                     ('Acta de matrimonio'),
                     ('DNI de cónyuges'),
                     ('Partida de nacimiento'),
                     ('Convenio de alimentos'),
                     ('Convenio de tenencia'),
                     ('Declaración jurada'),
                     ('Demanda de divorcio'),
                     ('Resolución judicial'),
                     ('Poder notarial'),
                     ('Constancia domiciliaria'),
                     ('Otros')
                    ) v(Nombre)
                    WHERE NOT EXISTS (SELECT 1 FROM [dbo].[TiposDocumento] td WHERE td.Nombre = v.Nombre);
                END

                /* 3) DocumentosPendientesAprobacion: upgrade columnas si existe */
                IF OBJECT_ID(N'[dbo].[DocumentosPendientesAprobacion]', N'U') IS NOT NULL
                BEGIN
                    /* renames legacy */
                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'FechaEnvio') IS NOT NULL
                       AND COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'FechaSubida') IS NULL
                    BEGIN
                        EXEC sp_rename 'dbo.DocumentosPendientesAprobacion.FechaEnvio', 'FechaSubida', 'COLUMN';
                    END

                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'Observacion') IS NOT NULL
                       AND COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'ObservacionesUsuario') IS NULL
                    BEGIN
                        EXEC sp_rename 'dbo.DocumentosPendientesAprobacion.Observacion', 'ObservacionesUsuario', 'COLUMN';
                    END

                    /* add missing columns */
                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'ObservacionesInternas') IS NULL
                        ALTER TABLE dbo.DocumentosPendientesAprobacion ADD ObservacionesInternas VARCHAR(800) NULL;

                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'IdTipoExpediente') IS NULL
                        ALTER TABLE dbo.DocumentosPendientesAprobacion ADD IdTipoExpediente INT NULL;

                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'NumeroExpediente') IS NULL
                        ALTER TABLE dbo.DocumentosPendientesAprobacion ADD NumeroExpediente VARCHAR(50) NULL;

                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'UrlArchivo') IS NULL
                        ALTER TABLE dbo.DocumentosPendientesAprobacion ADD UrlArchivo VARCHAR(255) NULL;

                    /* backfill for existing rows (dynamic SQL avoids name resolution errors) */
                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'UrlArchivo') IS NOT NULL
                        EXEC('UPDATE dbo.DocumentosPendientesAprobacion SET UrlArchivo = ISNULL(UrlArchivo, '''') WHERE UrlArchivo IS NULL;');

                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'NumeroExpediente') IS NOT NULL
                        EXEC('UPDATE dbo.DocumentosPendientesAprobacion SET NumeroExpediente = ISNULL(NumeroExpediente, ''N/D'') WHERE NumeroExpediente IS NULL;');

                    /* default tipo expediente -> Otros, if possible (dynamic SQL) */
                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'IdTipoExpediente') IS NOT NULL
                        EXEC('
                            UPDATE dbo.DocumentosPendientesAprobacion
                            SET IdTipoExpediente = ISNULL(IdTipoExpediente, (SELECT TOP 1 IdTipoExpediente FROM dbo.TiposExpediente WHERE Nombre = ''Otros''))
                            WHERE IdTipoExpediente IS NULL;
                        ');

                    /* enforce NOT NULL after backfill */
                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'IdTipoExpediente') IS NOT NULL
                        EXEC('ALTER TABLE dbo.DocumentosPendientesAprobacion ALTER COLUMN IdTipoExpediente INT NOT NULL;');

                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'NumeroExpediente') IS NOT NULL
                        EXEC('ALTER TABLE dbo.DocumentosPendientesAprobacion ALTER COLUMN NumeroExpediente VARCHAR(50) NOT NULL;');

                    IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'UrlArchivo') IS NOT NULL
                        EXEC('ALTER TABLE dbo.DocumentosPendientesAprobacion ALTER COLUMN UrlArchivo VARCHAR(255) NOT NULL;');

                    /* indexes */
                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_DocPend_FechaSubida' AND object_id = OBJECT_ID('dbo.DocumentosPendientesAprobacion'))
                        EXEC('CREATE NONCLUSTERED INDEX [IX_DocPend_FechaSubida] ON [dbo].[DocumentosPendientesAprobacion]([FechaSubida]);');

                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_DocPend_Estado' AND object_id = OBJECT_ID('dbo.DocumentosPendientesAprobacion'))
                        EXEC('CREATE NONCLUSTERED INDEX [IX_DocPend_Estado] ON [dbo].[DocumentosPendientesAprobacion]([Estado]);');

                    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_DocPend_IdUsuario' AND object_id = OBJECT_ID('dbo.DocumentosPendientesAprobacion'))
                        EXEC('CREATE NONCLUSTERED INDEX [IX_DocPend_IdUsuario] ON [dbo].[DocumentosPendientesAprobacion]([IdUsuarioEnvia]);');

                    /* foreign keys (only if base tables exist) */
                    IF OBJECT_ID(N'[dbo].[Usuarios]', N'U') IS NOT NULL
                        AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_DocPend_Usuarios')
                    BEGIN
                        ALTER TABLE dbo.DocumentosPendientesAprobacion
                        ADD CONSTRAINT [FK_DocPend_Usuarios] FOREIGN KEY ([IdUsuarioEnvia]) REFERENCES dbo.Usuarios([IdUsuario]);
                    END

                    IF OBJECT_ID(N'[dbo].[TiposDocumento]', N'U') IS NOT NULL
                        AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_DocPend_TiposDocumento')
                    BEGIN
                        ALTER TABLE dbo.DocumentosPendientesAprobacion
                        ADD CONSTRAINT [FK_DocPend_TiposDocumento] FOREIGN KEY ([IdTipoDocumento]) REFERENCES dbo.TiposDocumento([IdTipoDocumento]);
                    END

                    IF OBJECT_ID(N'[dbo].[TiposExpediente]', N'U') IS NOT NULL
                        AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_DocPend_TiposExpediente')
                    BEGIN
                        ALTER TABLE dbo.DocumentosPendientesAprobacion
                        ADD CONSTRAINT [FK_DocPend_TiposExpediente] FOREIGN KEY ([IdTipoExpediente]) REFERENCES dbo.TiposExpediente([IdTipoExpediente]);
                    END
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Sin rollback automático: esta migración es de sincronización incremental sin pérdida de datos.
        }
    }
}
