using System.Diagnostics;
using System.Web.WebPages.Html;
using AgricolaDH_GApp.DataAccess;
using AgricolaDH_GApp.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AgricolaDH_GApp.Services.Admin
{
    public class ReporteService
    {
        private readonly AppDbContext context;

        public ReporteService(AppDbContext _ctx)
        {
            context = _ctx;
        }

        public List<SelectListItem> GetAreas()
        {
            return context.Areas
                .AsNoTracking()
                .Select(a => new SelectListItem
                {
                    Value = a.IdArea.ToString(),
                    Text = a.Descripcion
                })
                .ToList();
        }

        public List<SelectListItem> GetSolicitantes()
        {
            return context.Usuarios
                .AsNoTracking()
                .Select(u => new SelectListItem
                {
                    Value = u.IdUsuario.ToString(),
                    Text = (u.Nombre ?? "") + " " + (u.ApellidoPaterno ?? "")
                })
                .ToList();
        }


        public List<ReporteEgresosVM> SelectReporteEgresos(
            DateTime? fechaInicio,
            DateTime? fechaFin,
            int? idArea,
            int? idSolicitante
)
        {
            var query =
                from log in context.LogsEgresos
                join e in context.Egresos
                    on log.IdLogsEgresos equals e.IdLogsEgresos
                join u in context.Usuarios
                    on log.IdSolicitante equals u.IdUsuario
                join a in context.Areas
                    on u.IdArea equals a.IdArea
                join productos in context.Productos
                    on e.IdProducto equals productos.IdProducto
                select new
                {
                    log.IdLogsEgresos,
                    log.Folio,
                    Serial = e.SerialNumber,
                    Solicitante = (u.Nombre ?? "") + " " + (u.ApellidoPaterno ?? ""),
                    log.Fecha,
                    u.IdArea,
                    Area = a.Descripcion,
                    u.IdUsuario,
                    NombreProducto = productos.NombreInterno + " - " + productos.Contenido + " " + productos.UnidadDeSKU
                };

            // 🔹 Filtros
            if (fechaInicio.HasValue)
                query = query.Where(x => x.Fecha >= fechaInicio.Value);

            if (fechaFin.HasValue)
                query = query.Where(x => x.Fecha < fechaFin.Value.Date.AddDays(1));

            if (idArea.HasValue)
                query = query.Where(x => x.IdArea == idArea.Value);

            if (idSolicitante.HasValue)
                query = query.Where(x => x.IdUsuario == idSolicitante.Value);

            var data = query.AsNoTracking().ToList();

            return data
                .GroupBy(x => x.IdLogsEgresos)
                .Select(g => new ReporteEgresosVM
                {
                    IdLogsEgresos = g.Key,
                    Folio = g.First().Folio ?? "",
                    Solicitante = g.First().Solicitante,
                    Fecha = g.First().Fecha,

                    Detalles = g.Select(x => new ReporteEgresoDetalleVM
                    {
                        Serial = x.Serial,
                        Solicitante = x.Solicitante,
                        Fecha = x.Fecha,
                        NombreProducto = x.NombreProducto
                    }).ToList()
                })
                .ToList();
        }

        public ReporteMovimientosVM SelectReporteMovimientos(
            int idMovimiento, // 2 = Entradas, 3 = Salidas
            DateTime? fechaInicio,
            DateTime? fechaFin,
            int? idArea,
            int? idSolicitante
        )
        {
            // Left joins: las altas desde Ingresos no siempre traen solicitante.
            var query =
                from lap in context.LogsAlmacenProductos
                join la in context.LogsAlmacen
                    on lap.IdLogsAlmacen equals la.IdLogsAlmacen
                join sol in context.Usuarios
                    on la.IdSolicitante equals sol.IdUsuario into solJoin
                from sol in solJoin.DefaultIfEmpty()
                join alm in context.Usuarios
                    on la.IdAlmacenista equals alm.IdUsuario into almJoin
                from alm in almJoin.DefaultIfEmpty()
                // Altas desde Ingresos: el log no trae almacenista; se usa quien recibió el ingreso.
                join ing in context.Ingresos
                    on la.IdIngreso equals ing.IdIngreso into ingJoin
                from ing in ingJoin.DefaultIfEmpty()
                join rec in context.Usuarios
                    on ing.IdUsuario equals rec.IdUsuario into recJoin
                from rec in recJoin.DefaultIfEmpty()
                join productos in context.Productos
                    on lap.IdProducto equals productos.IdProducto
                select new
                {
                    lap.IdLogsAlmacen,
                    lap.SerialKey,
                    la.Fecha,
                    la.IdMovimiento,
                    la.IdIngreso,
                    la.RazonUso,
                    IdUsuario = sol != null ? (int?)sol.IdUsuario : null,
                    IdArea = sol != null ? (int?)sol.IdArea : null,
                    Solicitante = sol != null ? (sol.Nombre ?? "") + " " + (sol.ApellidoPaterno ?? "") : null,
                    Almacenista = alm != null ? (alm.Nombre ?? "") + " " + (alm.ApellidoPaterno ?? "")
                        : rec != null ? (rec.Nombre ?? "") + " " + (rec.ApellidoPaterno ?? "") : null,
                    Nombre = productos.NombreInterno + " - " + productos.Contenido + " " + productos.UnidadDeSKU,
                    la.Folio
                };

            // 🔹 Tipo movimiento
            query = query.Where(x => x.IdMovimiento == idMovimiento);

            // 🔹 Filtros
            if (fechaInicio.HasValue)
                query = query.Where(x => x.Fecha >= fechaInicio.Value);

            if (fechaFin.HasValue)
                query = query.Where(x => x.Fecha < fechaFin.Value.Date.AddDays(1));

            if (idArea.HasValue)
                query = query.Where(x => x.IdArea == idArea.Value);

            if (idSolicitante.HasValue)
                query = query.Where(x => x.IdUsuario == idSolicitante.Value);

            var data = query.AsNoTracking().ToList();

            var movimientos = data
                .GroupBy(x => x.IdLogsAlmacen)
                .Select(g =>
                {
                    var f = g.First();
                    return new MovimientoAlmacenVM
                    {
                        IdLogsAlmacen = (int)g.Key,
                        Fecha = f.Fecha,
                        Solicitante = f.Solicitante ?? "—",
                        Almacenista = f.Almacenista ?? "—",
                        Folio = f.Folio,
                        IdIngreso = f.IdIngreso,
                        RazonUso = f.RazonUso,
                        Tipo = f.IdMovimiento == 3 ? "Salida" : f.IdIngreso != null ? "Ingreso" : "Entrada",
                        Productos = g.Select(p => new MovimientoProductoVM
                        {
                            SerialKey = p.SerialKey,
                            Solicitante = p.Solicitante ?? "",
                            Nombre = p.Nombre
                        }).ToList(),
                        Resumen = g
                            .GroupBy(p => p.Nombre)
                            .Select(pg => new MovimientoCantidadVM
                            {
                                Nombre = pg.Key,
                                Cantidad = pg.Count(),
                                Seriales = pg.Select(p => p.SerialKey ?? "").OrderBy(x => x).ToList()
                            })
                            .OrderBy(r => r.Nombre)
                            .ToList()
                    };
                })
                .OrderByDescending(m => m.Fecha)
                .ToList();

            return new ReporteMovimientosVM
            {
                Movimientos = movimientos
            };
        }


    }
}
