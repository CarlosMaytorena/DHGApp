using AgricolaDH_GApp.Models;

namespace AgricolaDH_GApp.ViewModels
{
    /// <summary>
    /// Datos del comprobante imprimible de un ingreso (una recepción, total o parcial, de una orden).
    /// </summary>
    public class ComprobanteIngresoVM
    {
        public Ingreso ingreso { get; set; } = new Ingreso();
        public OrdenDeCompraTable ordenDeCompra { get; set; } = new OrdenDeCompraTable();
        public string recibio { get; set; } = "";
        public List<string> folios { get; set; } = new List<string>();
        public List<ComprobanteIngresoLinea> lineas { get; set; } = new List<ComprobanteIngresoLinea>();

        // Verificación: código firmado (null si no hay llave configurada) y URL absoluta para el QR.
        public string? codigoVerificacion { get; set; }
        public string? urlVerificacion { get; set; }
    }

    /// <summary>
    /// Resultado de verificar un comprobante: los datos que muestra son siempre los del sistema,
    /// no los del papel.
    /// </summary>
    public class VerificacionComprobanteVM
    {
        public int? idIngreso { get; set; }
        public string? codigo { get; set; }
        // "valido", "invalido", "cancelado", "noencontrado", "nodisponible" o null (formulario vacío)
        public string? resultado { get; set; }
        public ComprobanteIngresoVM? comprobante { get; set; }
    }

    public class ComprobanteIngresoLinea
    {
        public string Producto { get; set; } = "";
        public int Ordenado { get; set; }
        public int RecibidoEnEsteIngreso { get; set; }
        // Recibido acumulado hasta este ingreso inclusive (sin contar ingresos cancelados ni posteriores).
        public int AcumuladoAlMomento { get; set; }
        public int Pendiente => Math.Max(0, Ordenado - AcumuladoAlMomento);
    }

    /// <summary>
    /// Renglón de la lista "Ingresos registrados" en el formulario de Ingresos, para reimprimir comprobantes.
    /// </summary>
    public class IngresoResumen
    {
        public int IdIngreso { get; set; }
        public DateTime Fecha { get; set; }
        public string Usuario { get; set; } = "";
        public int Piezas { get; set; }
    }
}
