using AgricolaDH_GApp.Controllers.Admin;
using AgricolaDH_GApp.Models;

namespace AgricolaDH_GApp.ViewModels
{
    public class RequisicionesVM
    {
        public List<OrdenDeCompraTable> requisicionList { get; set; }
        public List<OrdenDeCompraTable> requisicionAceptadaList { get; set; }
        public List<OrdenDeCompraTable> requisicionCerradaList { get; set; }
        public List<OrdenDeCompraTable> requisicionRechazadaList { get; set; }
        public OrdenDeCompra requisicion { get; set; }
        public List<ProductoOrdenar> productosOrdenar { get; set; }

        //Dropdowns
        public List<UsuarioDropdown> solicitanteList { get; set; }
        public List<Proveedor> proveedorList { get; set; }
        public List<Area> areaList { get; set; }
        public List<Cultivo> cultivoList { get; set; }
        public List<Rancho> ranchoList { get; set; }
        public List<Etapa> etapaList { get; set; }
        public List<Temporada> temporadaList { get; set; }
        public List<Producto> productoList { get; set; }
        public bool esAutorizado { get; set; }
        public bool puedeCerrar { get; set; }

        // Filtros de periodo de las bandejas. Van en el modelo (no en ViewBag) porque
        // las acciones POST re-renderizan con ViewRenderService, que no recibe ViewBag.
        public int closedWeeks { get; set; } = 2;
        public int rejectedWeeks { get; set; } = 1;

        public RequisicionesVM()
        {
            requisicion = new OrdenDeCompra();

            //Dropdowns
            solicitanteList = new List<UsuarioDropdown>();
            proveedorList = new List<Proveedor>();
            areaList = new List<Area>();
            cultivoList = new List<Cultivo>();
            ranchoList = new List<Rancho>();
            etapaList = new List<Etapa>();
            temporadaList = new List<Temporada>();
            productoList = new List<Producto>();
            esAutorizado = true;
            puedeCerrar = true;
        }
    }
}
