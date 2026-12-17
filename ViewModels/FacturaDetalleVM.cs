namespace AgricolaDH_GApp.ViewModels
{
    /// <summary>
    /// Renglón de la vista previa de una factura. Cada concepto del XML cae en uno de estos estados:
    /// "orden"    – coincide con un producto de la orden (como siempre).
    /// "catalogo" – no está en la orden pero sí en el catálogo: al guardar se agrega a la orden
    ///              como renglón nuevo con la cantidad facturada.
    /// "nuevo"    – no existe en el catálogo: si AgregarAlCatalogo, al guardar se da de alta en el
    ///              catálogo y se agrega a la orden; si no, se guarda como gasto adicional.
    /// </summary>
    public class FacturaDetalleVM
    {
        public const string EstadoOrden = "orden";
        public const string EstadoCatalogo = "catalogo";
        public const string EstadoNuevo = "nuevo";

        public int? IdProductoOrdenar { get; set; }
        public string Producto { get; set; }
        public bool EsExtra { get; set; }
        public int CantidadFacturada { get; set; }
        public decimal? PrecioUnitario { get; set; }
        public decimal? PrecioTotal { get; set; }

        public string Estado { get; set; } = EstadoOrden;

        // Producto del catálogo (Estado = "catalogo").
        public int? IdProducto { get; set; }

        // Cantidad tal como viene en el XML; para un producto nuevo la cantidad en piezas
        // se calcula al guardar, con el Contenido/CalculoAlterno que se capture.
        public decimal CantidadXml { get; set; }

        // Datos del alta en catálogo (Estado = "nuevo"), prellenados desde la factura.
        public bool AgregarAlCatalogo { get; set; } = true;
        public string? ClaveProveedor { get; set; }
        // true si la clave vino en la factura (NoIdentificacion numérico): no se puede editar,
        // porque con ella se reconoce el producto en futuras facturas.
        public bool ClaveDesdeFactura { get; set; }
        public string? NombreProducto { get; set; }
        public string? NombreInterno { get; set; }
        public string? Compania { get; set; }
        public string? UnidadDeVenta { get; set; }
        public string? UnidadDeSKU { get; set; }
        public decimal? Contenido { get; set; }
        public bool CalculoAlterno { get; set; }
        public string? SKUInterno { get; set; }
        public string? Descripcion { get; set; }
    }
}
