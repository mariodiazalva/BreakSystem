/*
  Ejecutar en SSMS con la base DBBREAKSYSTEM seleccionada (o descomenta USE).
  Crea todas las tablas que espera BreakSystem según ApplicationDbContext.
*/

USE [DBBREAKSYSTEM];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'[dbo].[Historiales]', N'U') IS NOT NULL DROP TABLE [dbo].[Historiales];
IF OBJECT_ID(N'[dbo].[Pagos]', N'U') IS NOT NULL DROP TABLE [dbo].[Pagos];
IF OBJECT_ID(N'[dbo].[Documentos]', N'U') IS NOT NULL DROP TABLE [dbo].[Documentos];
IF OBJECT_ID(N'[dbo].[Conyuges]', N'U') IS NOT NULL DROP TABLE [dbo].[Conyuges];
IF OBJECT_ID(N'[dbo].[Expedientes]', N'U') IS NOT NULL DROP TABLE [dbo].[Expedientes];
IF OBJECT_ID(N'[dbo].[Usuarios]', N'U') IS NOT NULL DROP TABLE [dbo].[Usuarios];
IF OBJECT_ID(N'[dbo].[Roles]', N'U') IS NOT NULL DROP TABLE [dbo].[Roles];
IF OBJECT_ID(N'[dbo].[EstadosExpediente]', N'U') IS NOT NULL DROP TABLE [dbo].[EstadosExpediente];
IF OBJECT_ID(N'[dbo].[TiposDocumento]', N'U') IS NOT NULL DROP TABLE [dbo].[TiposDocumento];
IF OBJECT_ID(N'[dbo].[TiposPago]', N'U') IS NOT NULL DROP TABLE [dbo].[TiposPago];
GO

CREATE TABLE [dbo].[Roles] (
  [IdRol]            INT IDENTITY(1,1) NOT NULL,
  [NombreRol]        VARCHAR(50)  NOT NULL,
  [Descripcion]      VARCHAR(200) NULL,
  [Activo]           BIT NOT NULL CONSTRAINT [DF_Roles_Activo] DEFAULT (1),
  CONSTRAINT [PK_Roles] PRIMARY KEY CLUSTERED ([IdRol])
);
CREATE UNIQUE NONCLUSTERED INDEX [IX_Roles_NombreRol] ON [dbo].[Roles]([NombreRol]);

CREATE TABLE [dbo].[EstadosExpediente] (
  [IdEstado]     INT IDENTITY(1,1) NOT NULL,
  [NombreEstado] VARCHAR(50) NOT NULL,
  [OrdenProceso] INT NOT NULL CONSTRAINT [DF_EstadosExpediente_Orden] DEFAULT (0),
  [Activo]       BIT NOT NULL CONSTRAINT [DF_EstadosExpediente_Activo] DEFAULT (1),
  CONSTRAINT [PK_EstadosExpediente] PRIMARY KEY CLUSTERED ([IdEstado])
);
CREATE UNIQUE NONCLUSTERED INDEX [IX_EstadosExpediente_Nombre] ON [dbo].[EstadosExpediente]([NombreEstado]);

CREATE TABLE [dbo].[TiposDocumento] (
  [IdTipoDocumento] INT IDENTITY(1,1) NOT NULL,
  [Nombre] VARCHAR(100) NOT NULL,
  [EsObligatorio] BIT NOT NULL CONSTRAINT [DF_TiposDocumento_EsObligatorio] DEFAULT (0),
  [Activo] BIT NOT NULL CONSTRAINT [DF_TiposDocumento_Activo] DEFAULT (1),
  CONSTRAINT [PK_TiposDocumento] PRIMARY KEY CLUSTERED ([IdTipoDocumento])
);
CREATE UNIQUE NONCLUSTERED INDEX [IX_TiposDocumento_Nombre] ON [dbo].[TiposDocumento]([Nombre]);

CREATE TABLE [dbo].[TiposPago] (
  [IdTipoPago]            INT IDENTITY(1,1) NOT NULL,
  [Nombre]                VARCHAR(50) NOT NULL,
  [EsUnicoPorExpediente]  BIT NOT NULL CONSTRAINT [DF_TiposPago_EsUnico] DEFAULT (1),
  CONSTRAINT [PK_TiposPago] PRIMARY KEY CLUSTERED ([IdTipoPago])
);
CREATE UNIQUE NONCLUSTERED INDEX [IX_TiposPago_Nombre] ON [dbo].[TiposPago]([Nombre]);

CREATE TABLE [dbo].[Usuarios] (
  [IdUsuario]     INT IDENTITY(1,1) NOT NULL,
  [Nombre]        VARCHAR(100) NOT NULL,
  [Correo]        VARCHAR(100) NOT NULL,
  [PasswordHash]  VARCHAR(255) NOT NULL,
  [IdRol]         INT NOT NULL,
  [Activo]        BIT NOT NULL CONSTRAINT [DF_Usuarios_Activo] DEFAULT (1),
  [FechaCreacion] DATETIME NOT NULL CONSTRAINT [DF_Usuarios_FechaCreacion] DEFAULT (GETDATE()),
  CONSTRAINT [PK_Usuarios] PRIMARY KEY CLUSTERED ([IdUsuario]),
  CONSTRAINT [FK_Usuarios_Roles] FOREIGN KEY ([IdRol]) REFERENCES [dbo].[Roles]([IdRol])
);
CREATE UNIQUE NONCLUSTERED INDEX [IX_Usuarios_Correo] ON [dbo].[Usuarios]([Correo]);

CREATE TABLE [dbo].[Expedientes] (
  [IdExpediente]     INT IDENTITY(1,1) NOT NULL,
  [CodigoExpediente] VARCHAR(20) NOT NULL,
  [FechaRegistro]    DATETIME NOT NULL CONSTRAINT [DF_Expedientes_FechaRegistro] DEFAULT (GETDATE()),
  [IdEstado]         INT NOT NULL,
  [FechaAudiencia]   DATETIME NULL,
  [FechaFundado]     DATETIME NULL,
  [FechaDisolucion]  DATETIME NULL,
  [IdUsuarioCreador] INT NOT NULL,
  [Activo]           BIT NOT NULL CONSTRAINT [DF_Expedientes_Activo] DEFAULT (1),
  CONSTRAINT [PK_Expedientes] PRIMARY KEY CLUSTERED ([IdExpediente]),
  CONSTRAINT [FK_Expedientes_Estados] FOREIGN KEY ([IdEstado]) REFERENCES [dbo].[EstadosExpediente]([IdEstado]),
  CONSTRAINT [FK_Expedientes_Usuarios] FOREIGN KEY ([IdUsuarioCreador]) REFERENCES [dbo].[Usuarios]([IdUsuario])
);
CREATE UNIQUE NONCLUSTERED INDEX [IX_Expedientes_Codigo] ON [dbo].[Expedientes]([CodigoExpediente]);
CREATE NONCLUSTERED INDEX [IX_Expedientes_IdUsuario] ON [dbo].[Expedientes]([IdUsuarioCreador]);

CREATE TABLE [dbo].[Conyuges] (
  [IdConyuge]         INT IDENTITY(1,1) NOT NULL,
  [Nombres]           VARCHAR(150) NOT NULL,
  [DNI]               VARCHAR(8)   NOT NULL,
  [FechaNacimiento]   DATE         NOT NULL,
  [Direccion]         VARCHAR(200) NOT NULL,
  [Correo]            VARCHAR(100) NULL,
  [IdExpediente]      INT NOT NULL,
  [Activo]            BIT NOT NULL CONSTRAINT [DF_Conyuges_Activo] DEFAULT (1),
  CONSTRAINT [PK_Conyuges] PRIMARY KEY CLUSTERED ([IdConyuge]),
  CONSTRAINT [FK_Conyuges_Expedientes] FOREIGN KEY ([IdExpediente]) REFERENCES [dbo].[Expedientes]([IdExpediente])
);
CREATE UNIQUE NONCLUSTERED INDEX [IX_Conyuges_Dni] ON [dbo].[Conyuges]([DNI]);
CREATE NONCLUSTERED INDEX [IX_Conyuges_Expediente] ON [dbo].[Conyuges]([IdExpediente]);

CREATE TABLE [dbo].[Documentos] (
  [IdDocumento]     INT IDENTITY(1,1) NOT NULL,
  [NombreArchivo]   VARCHAR(150) NOT NULL,
  [RutaArchivo]     VARCHAR(255) NOT NULL,
  [FechaCarga]      DATETIME NOT NULL CONSTRAINT [DF_Documentos_FechaCarga] DEFAULT (GETDATE()),
  [IdTipoDocumento] INT NOT NULL,
  [IdExpediente]    INT NOT NULL,
  [Activo]          BIT NOT NULL CONSTRAINT [DF_Documentos_Activo] DEFAULT (1),
  CONSTRAINT [PK_Documentos] PRIMARY KEY CLUSTERED ([IdDocumento]),
  CONSTRAINT [FK_Documentos_Expedientes] FOREIGN KEY ([IdExpediente]) REFERENCES [dbo].[Expedientes]([IdExpediente]),
  CONSTRAINT [FK_Documentos_Tipos] FOREIGN KEY ([IdTipoDocumento]) REFERENCES [dbo].[TiposDocumento]([IdTipoDocumento])
);
CREATE NONCLUSTERED INDEX [IX_Documentos_Expediente] ON [dbo].[Documentos]([IdExpediente]);

CREATE TABLE [dbo].[Pagos] (
  [IdPago]        INT IDENTITY(1,1) NOT NULL,
  [Monto]         DECIMAL(10,2) NOT NULL,
  [CodigoVoucher] VARCHAR(50) NOT NULL,
  [FechaPago]     DATETIME NOT NULL CONSTRAINT [DF_Pagos_FechaPago] DEFAULT (GETDATE()),
  [IdTipoPago]    INT NOT NULL,
  [IdExpediente]  INT NOT NULL,
  [Activo]        BIT NOT NULL CONSTRAINT [DF_Pagos_Activo] DEFAULT (1),
  CONSTRAINT [PK_Pagos] PRIMARY KEY CLUSTERED ([IdPago]),
  CONSTRAINT [FK_Pagos_Expedientes] FOREIGN KEY ([IdExpediente]) REFERENCES [dbo].[Expedientes]([IdExpediente]),
  CONSTRAINT [FK_Pagos_TiposPago] FOREIGN KEY ([IdTipoPago]) REFERENCES [dbo].[TiposPago]([IdTipoPago]),
  CONSTRAINT [UQ_Pago_Unico] UNIQUE ([IdExpediente], [IdTipoPago])
);
CREATE NONCLUSTERED INDEX [IX_Pagos_Expediente] ON [dbo].[Pagos]([IdExpediente]);

CREATE TABLE [dbo].[Historiales] (
  [IdHistorial]   INT IDENTITY(1,1) NOT NULL,
  [Accion]        VARCHAR(200) NOT NULL,
  [Fecha]         DATETIME NOT NULL CONSTRAINT [DF_Historiales_Fecha] DEFAULT (GETDATE()),
  [IdUsuario]     INT NOT NULL,
  [IdExpediente]  INT NOT NULL,
  CONSTRAINT [PK_Historiales] PRIMARY KEY CLUSTERED ([IdHistorial]),
  CONSTRAINT [FK_Historiales_Expedientes] FOREIGN KEY ([IdExpediente]) REFERENCES [dbo].[Expedientes]([IdExpediente]),
  CONSTRAINT [FK_Historiales_Usuarios] FOREIGN KEY ([IdUsuario]) REFERENCES [dbo].[Usuarios]([IdUsuario])
);
CREATE NONCLUSTERED INDEX [IX_Historiales_Expediente] ON [dbo].[Historiales]([IdExpediente]);
GO

/* Datos mínimos para poder iniciar sesión */
SET IDENTITY_INSERT [dbo].[Roles] ON;
INSERT INTO [dbo].[Roles] ([IdRol], [NombreRol], [Descripcion], [Activo])
VALUES (1, N'Administrador', N'Acceso completo', 1);
INSERT INTO [dbo].[Roles] ([IdRol], [NombreRol], [Descripcion], [Activo])
VALUES (2, N'Asistente', N'Acceso operativo limitado', 1);
SET IDENTITY_INSERT [dbo].[Roles] OFF;

/*
  Usuario de prueba: correo admin@breaksystem.local | contraseña en texto plano: Admin123!
  El código de login acepta texto plano una vez y lo guarda hasheado (ASP.NET Identity PasswordHasher).
*/
INSERT INTO [dbo].[Usuarios] ([Nombre], [Correo], [PasswordHash], [IdRol], [Activo])
VALUES (N'Administrador', N'admin@breaksystem.local', N'Admin123!', 1, 1);
GO
