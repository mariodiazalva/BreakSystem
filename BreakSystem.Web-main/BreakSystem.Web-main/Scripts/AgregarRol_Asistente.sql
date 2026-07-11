/*
  Ejecutar en SSMS (DBBREAKSYSTEM).
  Agrega el rol Asistente si no existe.
*/

USE [DBBREAKSYSTEM];
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE NombreRol = 'Asistente')
BEGIN
    INSERT INTO dbo.Roles (NombreRol, Descripcion, Activo)
    VALUES ('Asistente', 'Acceso operativo limitado', 1);
END
GO

