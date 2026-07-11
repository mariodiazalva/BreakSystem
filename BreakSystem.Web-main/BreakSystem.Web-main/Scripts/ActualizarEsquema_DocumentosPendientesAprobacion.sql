/*
  Ejecutar en SSMS (DBBREAKSYSTEM) una sola vez.
  Actualiza el esquema para el sistema de gestión documental (divorcio):
  - TiposExpediente (catálogo)
  - DocumentosPendientesAprobacion (metadata completa + estados)
  - Inserta catálogos reales (sin datos inventados de usuarios/documentos).
*/

USE [DBBREAKSYSTEM];
GO

/* ===========================
   1) Catálogo: TiposExpediente
   =========================== */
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
GO

/* Inserta opciones reales si no existen */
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
WHERE NOT EXISTS (
  SELECT 1 FROM [dbo].[TiposExpediente] te WHERE te.Nombre = v.Nombre
);
GO

/* ===========================
   2) Catálogo: TiposDocumento
   =========================== */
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
    WHERE NOT EXISTS (
      SELECT 1 FROM [dbo].[TiposDocumento] td WHERE td.Nombre = v.Nombre
    );
END
GO

IF OBJECT_ID(N'[dbo].[DocumentosPendientesAprobacion]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DocumentosPendientesAprobacion] (
      [IdDocumentoPendiente] INT IDENTITY(1,1) NOT NULL,
      [IdTipoDocumento]      INT NOT NULL,
      [IdTipoExpediente]     INT NOT NULL,
      [NumeroExpediente]     VARCHAR(50) NOT NULL,
      [ObservacionesUsuario] VARCHAR(800) NULL,
      [ObservacionesInternas] VARCHAR(800) NULL,
      [NombreArchivo]        VARCHAR(150) NOT NULL,
      [RutaArchivo]          VARCHAR(255) NOT NULL,
      [UrlArchivo]           VARCHAR(255) NOT NULL CONSTRAINT [DF_DocPend_UrlArchivo] DEFAULT (''),
      [FechaSubida]          DATETIME NOT NULL CONSTRAINT [DF_DocPend_FechaSubida] DEFAULT (GETDATE()),
      [Estado]               VARCHAR(20) NOT NULL CONSTRAINT [DF_DocPend_Estado] DEFAULT ('Pendiente'),
      [IdUsuarioEnvia]       INT NOT NULL CONSTRAINT [DF_DocPend_IdUsuarioEnvia] DEFAULT (0),
      CONSTRAINT [PK_DocumentosPendientesAprobacion] PRIMARY KEY CLUSTERED ([IdDocumentoPendiente])
    );

    CREATE NONCLUSTERED INDEX [IX_DocPend_Estado] ON [dbo].[DocumentosPendientesAprobacion]([Estado]);
    CREATE NONCLUSTERED INDEX [IX_DocPend_FechaSubida] ON [dbo].[DocumentosPendientesAprobacion]([FechaSubida]);
    CREATE NONCLUSTERED INDEX [IX_DocPend_IdUsuario] ON [dbo].[DocumentosPendientesAprobacion]([IdUsuarioEnvia]);
    CREATE NONCLUSTERED INDEX [IX_DocPend_NumeroExp] ON [dbo].[DocumentosPendientesAprobacion]([NumeroExpediente]);
END
GO

/* ===========================
   3) Compatibilidad: si la tabla ya existía (versión antigua), actualizar columnas
   =========================== */
IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'FechaEnvio') IS NOT NULL
    AND COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'FechaSubida') IS NULL
BEGIN
    EXEC sp_rename 'dbo.DocumentosPendientesAprobacion.FechaEnvio', 'FechaSubida', 'COLUMN';
END
GO

IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'Observacion') IS NOT NULL
    AND COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'ObservacionesUsuario') IS NULL
BEGIN
    EXEC sp_rename 'dbo.DocumentosPendientesAprobacion.Observacion', 'ObservacionesUsuario', 'COLUMN';
END
GO

IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'ObservacionesInternas') IS NULL
BEGIN
    ALTER TABLE [dbo].[DocumentosPendientesAprobacion]
    ADD [ObservacionesInternas] VARCHAR(800) NULL;
END
GO

IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'IdTipoExpediente') IS NULL
BEGIN
    ALTER TABLE [dbo].[DocumentosPendientesAprobacion]
    ADD [IdTipoExpediente] INT NULL;
END
GO

IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'NumeroExpediente') IS NULL
BEGIN
    ALTER TABLE [dbo].[DocumentosPendientesAprobacion]
    ADD [NumeroExpediente] VARCHAR(50) NULL;
END
GO

IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'UrlArchivo') IS NULL
BEGIN
    ALTER TABLE [dbo].[DocumentosPendientesAprobacion]
    ADD [UrlArchivo] VARCHAR(255) NULL;
END
GO

/* Rellenos mínimos para registros antiguos (si existieran) */
UPDATE [dbo].[DocumentosPendientesAprobacion]
SET [UrlArchivo] = ISNULL([UrlArchivo], '')
WHERE [UrlArchivo] IS NULL;
GO

UPDATE [dbo].[DocumentosPendientesAprobacion]
SET [NumeroExpediente] = ISNULL([NumeroExpediente], 'N/D')
WHERE [NumeroExpediente] IS NULL;
GO

/* Si existe el catálogo, intenta asignar "Otros" como tipo por defecto */
IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'IdTipoExpediente') IS NOT NULL
BEGIN
    DECLARE @OtrosId INT = (SELECT TOP 1 IdTipoExpediente FROM dbo.TiposExpediente WHERE Nombre = 'Otros');
    IF @OtrosId IS NOT NULL
    BEGIN
        UPDATE dbo.DocumentosPendientesAprobacion
        SET IdTipoExpediente = ISNULL(IdTipoExpediente, @OtrosId)
        WHERE IdTipoExpediente IS NULL;
    END
END
GO

/* Ajusta a NOT NULL cuando ya hay datos */
IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'IdTipoExpediente') IS NOT NULL
BEGIN
    ALTER TABLE dbo.DocumentosPendientesAprobacion
    ALTER COLUMN IdTipoExpediente INT NOT NULL;
END
GO

IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'NumeroExpediente') IS NOT NULL
BEGIN
    ALTER TABLE dbo.DocumentosPendientesAprobacion
    ALTER COLUMN NumeroExpediente VARCHAR(50) NOT NULL;
END
GO

IF COL_LENGTH('dbo.DocumentosPendientesAprobacion', 'UrlArchivo') IS NOT NULL
BEGIN
    ALTER TABLE dbo.DocumentosPendientesAprobacion
    ALTER COLUMN UrlArchivo VARCHAR(255) NOT NULL;
END
GO

/* Índices faltantes */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_DocPend_FechaSubida' AND object_id = OBJECT_ID('dbo.DocumentosPendientesAprobacion'))
    CREATE NONCLUSTERED INDEX [IX_DocPend_FechaSubida] ON [dbo].[DocumentosPendientesAprobacion]([FechaSubida]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_DocPend_IdUsuario' AND object_id = OBJECT_ID('dbo.DocumentosPendientesAprobacion'))
    CREATE NONCLUSTERED INDEX [IX_DocPend_IdUsuario] ON [dbo].[DocumentosPendientesAprobacion]([IdUsuarioEnvia]);
GO

/* FKs (si existen tablas base) */
IF OBJECT_ID(N'[dbo].[Usuarios]', N'U') IS NOT NULL
    AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_DocPend_Usuarios')
BEGIN
    ALTER TABLE dbo.DocumentosPendientesAprobacion
    ADD CONSTRAINT [FK_DocPend_Usuarios] FOREIGN KEY ([IdUsuarioEnvia]) REFERENCES dbo.Usuarios([IdUsuario]);
END
GO

IF OBJECT_ID(N'[dbo].[TiposDocumento]', N'U') IS NOT NULL
    AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_DocPend_TiposDocumento')
BEGIN
    ALTER TABLE dbo.DocumentosPendientesAprobacion
    ADD CONSTRAINT [FK_DocPend_TiposDocumento] FOREIGN KEY ([IdTipoDocumento]) REFERENCES dbo.TiposDocumento([IdTipoDocumento]);
END
GO

IF OBJECT_ID(N'[dbo].[TiposExpediente]', N'U') IS NOT NULL
    AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_DocPend_TiposExpediente')
BEGIN
    ALTER TABLE dbo.DocumentosPendientesAprobacion
    ADD CONSTRAINT [FK_DocPend_TiposExpediente] FOREIGN KEY ([IdTipoExpediente]) REFERENCES dbo.TiposExpediente([IdTipoExpediente]);
END
GO

