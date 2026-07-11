-- Ejecutar si la columna Color aún no existe en EventosCalendario
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.EventosCalendario') AND name = N'Color'
)
BEGIN
    ALTER TABLE dbo.EventosCalendario
    ADD Color varchar(7) NOT NULL
        CONSTRAINT DF_EventosCalendario_Color DEFAULT '#7c3aed';
END
GO
