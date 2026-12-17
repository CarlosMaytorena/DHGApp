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
        // Motivo por el que la última etiqueta escaneada no se agregó a la lista.
        public string? avisoEscaneo { get; set; }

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
}
