namespace AgricolaDH_GApp.ViewModels
{
    /// <summary>Renglón de la pantalla de Comprobantes de Almacén (un folio = un movimiento).</summary>
    public class ComprobanteAlmacenResumen
    {
        public int IdLogsAlmacen { get; set; }
        public string? Folio { get; set; }
        public DateTime Fecha { get; set; }
        public string Tipo { get; set; } = "";
        public int? IdIngreso { get; set; }
        public string? Almacenista { get; set; }
        public string? Solicitante { get; set; }
        public string? RazonUso { get; set; }
        public int Piezas { get; set; }
        public int Productos { get; set; }
    }

    public class ComprobantesAlmacenVM
    {
        public DateTime Desde { get; set; }
        public DateTime Hasta { get; set; }
        public string? Tipo { get; set; }
        public List<ComprobanteAlmacenResumen> comprobantes { get; set; } = new();
    }

    /// <summary>Línea del comprobante: un producto con su cantidad y las etiquetas que salieron/entraron.</summary>
    public class ComprobanteAlmacenLinea
    {
        public string Producto { get; set; } = "";
        public string? Descripcion { get; set; }
        public int Cantidad { get; set; }
        public List<string> Seriales { get; set; } = new();
    }

    public class ComprobanteAlmacenVM
    {
        public ComprobanteAlmacenResumen encabezado { get; set; } = new();
        public List<ComprobanteAlmacenLinea> lineas { get; set; } = new();
        public string? codigoVerificacion { get; set; }
        public string? urlVerificacion { get; set; }
    }

    public class VerificacionComprobanteAlmacenVM
    {
        public string? folio { get; set; }
        public string? codigo { get; set; }
        // "valido", "invalido", "noencontrado", "nodisponible" o null (formulario vacío)
        public string? resultado { get; set; }
        public ComprobanteAlmacenVM? comprobante { get; set; }
    }
}
