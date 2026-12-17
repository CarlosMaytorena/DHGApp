-- Agrega IdFacturaOrigen a ProductosOrdenar.
-- Se llena cuando el renglón de la orden lo agregó la carga de una factura
-- (producto que no venía en la requisición: ya existía en el catálogo o se dio
-- de alta desde la factura). Las pantallas muestran un icono en esos renglones.
-- NULL = renglón original de la requisición (o agregado desde Ingresos).
--
-- CORRER EN LA BD ANTES DE DESPLEGAR EL CÓDIGO: EF mapea la columna y
-- cualquier consulta a ProductosOrdenar falla si no existe.

IF COL_LENGTH('dbo.ProductosOrdenar', 'IdFacturaOrigen') IS NULL
BEGIN
    ALTER TABLE dbo.ProductosOrdenar ADD IdFacturaOrigen INT NULL;
END
GO
