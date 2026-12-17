-- Agrega RazonUso a LogsAlmacen.
-- La razón de una Entrada/Salida manual se guardaba solo en el renglón de Almacen
-- del serial, y el siguiente movimiento la sobrescribía. Ahora se guarda también
-- en el log de cada movimiento, para que el comprobante del folio la conserve.
-- NULL = movimientos anteriores a este cambio y altas desde Ingresos.
--
-- CORRER EN LA BD ANTES DE DESPLEGAR EL CÓDIGO: EF mapea la columna y
-- cualquier consulta a LogsAlmacen falla si no existe.

IF COL_LENGTH('dbo.LogsAlmacen', 'RazonUso') IS NULL
BEGIN
    ALTER TABLE dbo.LogsAlmacen ADD RazonUso NVARCHAR(500) NULL;
END
GO
