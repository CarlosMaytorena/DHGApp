-- Agrega Comentarios a LogsEgresos.
-- Campo opcional que se captura al generar un egreso (uno por folio).
-- NULL = egresos anteriores a este cambio o sin comentario.
--
-- CORRER EN LA BD ANTES DE DESPLEGAR EL CÓDIGO: EF mapea la columna y
-- cualquier consulta a LogsEgresos falla si no existe.

IF COL_LENGTH('dbo.LogsEgresos', 'Comentarios') IS NULL
BEGIN
    ALTER TABLE dbo.LogsEgresos ADD Comentarios NVARCHAR(500) NULL;
END
GO
