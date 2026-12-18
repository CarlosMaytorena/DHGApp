using AgricolaDH_GApp.Controllers.Admin;
using AgricolaDH_GApp.Models;

namespace AgricolaDH_GApp.ViewModels
{
    public class AlmacenVM
    {
        public List<Almacen> almacenLista { get; set; }
        public Almacen almacen { get; set; }

        public List<Usuario> usuariosList { get; set; }
        public List<UsuarioDropdown> ingenieroList { get; set; }
        public Producto producto { get; set; }
        public string sourceView { get; set; }
        // Motivo por el que la última etiqueta escaneada no se agregó a la lista.
        public string? avisoEscaneo { get; set; }
        // La última etiqueta escaneada se acaba de agregar: la vista la resalta.
        public bool ultimoAgregado { get; set; }
        public LogsAlmacen logsAlmacen { get; set; }
        public LogsAlmacenProductos logsAlmacenProductos { get; set; }


        public AlmacenVM()
        {
            almacenLista = new List<Almacen>();
            almacen = new Almacen();
            usuariosList = new List<Usuario>();
            ingenieroList = new List<UsuarioDropdown>();
            producto = new Producto();
            logsAlmacen = new LogsAlmacen();
            sourceView = string.Empty;
            logsAlmacenProductos = new LogsAlmacenProductos();
        }        
    }

    /// <summary>Renglón del detalle por serial en la pantalla principal de Almacén.</summary>
    public class DetalleSerialAlmacenVM
    {
        public string? SerialNumber { get; set; }
        public string? Estatus { get; set; }
        public string? Movimiento { get; set; }
        public string? Almacenista { get; set; }
        public string? Solicitante { get; set; }
        public string? RazonUso { get; set; }
        public DateTime Fecha { get; set; }
    }
}
