using AgricolaDH_GApp.Controllers.Admin;
using AgricolaDH_GApp.Models;

namespace AgricolaDH_GApp.ViewModels
{
    public class EgresosVM
    {
        public List<Egreso> egresosLista { get; set; }
        public Egreso egreso { get; set; }
        public Almacen almacen { get; set; }
        public List<Almacen> almacenLista { get; set; }


        public List<Producto> productosList { get; set; }
        public List<Usuario> usuariosList { get; set; }
        public List<UsuarioDropdown> ingenieroList { get; set; }
        // Solicitantes válidos de un egreso: Administradores y Almacén.
        public List<UsuarioDropdown> solicitantesList { get; set; }
        public Producto producto { get; set; }
        public string? folio { get; set; }

        // Lista principal: egresos agrupados por folio, filtrados por fecha del egreso.
        public DateTime Desde { get; set; }
        public DateTime Hasta { get; set; }
        public List<EgresoFolioVM> folios { get; set; } = new();
        // Motivo por el que la última etiqueta escaneada no se agregó a la lista.
        public string? avisoEscaneo { get; set; }
        // La última etiqueta escaneada se acaba de agregar: la vista la resalta.
        public bool ultimoAgregado { get; set; }

        public EgresosVM()
        {
            egresosLista = new List<Egreso>();
            egreso = new Egreso();
            productosList = new List<Producto>();
            usuariosList = new List<Usuario>();
            ingenieroList = new List<UsuarioDropdown>();
            solicitantesList = new List<UsuarioDropdown>();
            almacenLista = new List<Almacen>();
            producto = new Producto();

        }        
    }

    public class EgresoFolioVM
    {
        public int? IdLogsEgresos { get; set; }
        public string? Folio { get; set; }
        public DateTime Fecha { get; set; }
        public string? Solicitante { get; set; }
        public string? Comentarios { get; set; }
        public bool ConFotoAntes { get; set; }
        public bool ConFotoDespues { get; set; }
        public List<EgresoLineaVM> lineas { get; set; } = new();
        public int Piezas => lineas.Count;
        public int Productos => lineas.Select(l => l.Producto).Distinct().Count();
    }

    public class EgresoLineaVM
    {
        public int IdEgreso { get; set; }
        public string SerialNumber { get; set; } = "";
        public string? Producto { get; set; }
    }
}
