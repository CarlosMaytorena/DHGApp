-- Agrega FechaAceptacion a OrdenesDeCompra.
-- Se llena solo cuando la requisición se acepta; la pestaña "Cerradas"
-- (Requisiciones e Ingresos) filtra el límite de semanas por esta fecha.
--
-- CORRER EN LA BD ANTES DE DESPLEGAR EL CÓDIGO: EF mapea la columna y
-- cualquier consulta a OrdenesDeCompra falla si no existe.

IF COL_LENGTH('dbo.OrdenesDeCompra', 'FechaAceptacion') IS NULL
BEGIN
    ALTER TABLE dbo.OrdenesDeCompra ADD FechaAceptacion DATETIME NULL;
END
GO

-- Backfill: órdenes que ya pasaron por aceptación (todo excepto Enviado=1 y Rechazado=3).
-- FechaOrdenDeCompra se escribía en el momento de aceptar/rechazar.
UPDATE dbo.OrdenesDeCompra
SET FechaAceptacion = FechaOrdenDeCompra
WHERE FechaAceptacion IS NULL
  AND FechaOrdenDeCompra IS NOT NULL
  AND IdOrdenDeCompraStatus NOT IN (1, 3);
GO
