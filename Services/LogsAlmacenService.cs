using AgricolaDH_GApp.Controllers.Admin;
using AgricolaDH_GApp.DataAccess;
using AgricolaDH_GApp.Models;
using AgricolaDH_GApp.ViewModels;
using Microsoft.EntityFrameworkCore;
using System.Transactions;

namespace AgricolaDH_GApp.Services
{
    public class LogsAlmacenService
    {
        private readonly AppDbContext context;

        public LogsAlmacenService(AppDbContext _ctx)
        {
            context = _ctx;
        }

        /// <summary>
        /// Folios de almacén (un movimiento cada uno) entre dos fechas, del más reciente al más
        /// antiguo. tipo: null/"" = todos, "Entrada", "Salida" o "Ingreso".
        /// </summary>
        public List<ComprobanteAlmacenResumen> SelectComprobantes(DateTime desde, DateTime hasta, string? tipo = null)
        {
            DateTime inicio = desde.Date;
            DateTime fin = hasta.Date.AddDays(1);

            var lista = ConsultaResumen()
                .Where(c => c.Fecha >= inicio && c.Fecha < fin)
                .OrderByDescending(c => c.Fecha)
                .ThenByDescending(c => c.IdLogsAlmacen)
                .ToList();

            if (!string.IsNullOrWhiteSpace(tipo))
            {
                lista = lista.Where(c => c.Tipo == tipo).ToList();
            }
            return lista;
        }

        public ComprobanteAlmacenVM? SelectComprobante(int idLogsAlmacen)
        {
            var encabezado = ConsultaResumen().FirstOrDefault(c => c.IdLogsAlmacen == idLogsAlmacen);
            if (encabezado == null)
            {
                return null;
            }

            var productos = (
                from lp in context.LogsAlmacenProductos
                where lp.IdLogsAlmacen == idLogsAlmacen
                join p in context.Productos on lp.IdProducto equals p.IdProducto into prod
                from p in prod.DefaultIfEmpty()
                select new
                {
                    Producto = p != null ? p.NombreProducto : "Producto desconocido",
                    Descripcion = p != null ? p.Descripcion : null,
                    lp.SerialKey
                }).ToList();

            var lineas = productos
                .GroupBy(x => new { x.Producto, x.Descripcion })
                .OrderBy(g => g.Key.Producto)
                .Select(g => new ComprobanteAlmacenLinea
                {
                    Producto = g.Key.Producto ?? "",
                    Descripcion = g.Key.Descripcion,
                    Cantidad = g.Count(),
                    Seriales = g.Select(x => x.SerialKey ?? "").Where(s => s != "").OrderBy(s => s).ToList()
                })
                .ToList();

            return new ComprobanteAlmacenVM { encabezado = encabezado, lineas = lineas };
        }

        public ComprobanteAlmacenVM? SelectComprobantePorFolio(string folio)
        {
            var id = context.LogsAlmacen
                .Where(l => l.Folio == folio)
                .OrderByDescending(l => l.IdLogsAlmacen)
                .Select(l => l.IdLogsAlmacen)
                .FirstOrDefault();
            return id == null ? null : SelectComprobante(id.Value);
        }

        private IQueryable<ComprobanteAlmacenResumen> ConsultaResumen()
        {
            const int movimientoSalida = 3;

            return
                from l in context.LogsAlmacen
                join al in context.Usuarios on l.IdAlmacenista equals al.IdUsuario into alm
                from al in alm.DefaultIfEmpty()
                join so in context.Usuarios on l.IdSolicitante equals so.IdUsuario into sol
                from so in sol.DefaultIfEmpty()
                // Altas desde Ingresos: el log no trae almacenista; se usa quien recibió el ingreso.
                join ing in context.Ingresos on l.IdIngreso equals ing.IdIngreso into ingJoin
                from ing in ingJoin.DefaultIfEmpty()
                join rec in context.Usuarios on ing.IdUsuario equals rec.IdUsuario into recJoin
                from rec in recJoin.DefaultIfEmpty()
                select new ComprobanteAlmacenResumen
                {
                    IdLogsAlmacen = l.IdLogsAlmacen!.Value,
                    Folio = l.Folio,
                    Fecha = l.Fecha,
                    Tipo = l.IdMovimiento == movimientoSalida ? "Salida" : (l.IdIngreso != null ? "Ingreso" : "Entrada"),
                    IdIngreso = l.IdIngreso,
                    Almacenista = al != null ? al.Nombre + " " + al.ApellidoPaterno
                        : rec != null ? rec.Nombre + " " + rec.ApellidoPaterno : null,
                    Solicitante = so != null ? so.Nombre + " " + so.ApellidoPaterno : null,
                    RazonUso = l.RazonUso,
                    Piezas = context.LogsAlmacenProductos.Count(lp => lp.IdLogsAlmacen == l.IdLogsAlmacen),
                    Productos = context.LogsAlmacenProductos.Where(lp => lp.IdLogsAlmacen == l.IdLogsAlmacen)
                        .Select(lp => lp.IdProducto).Distinct().Count()
                };
        }

        public LogsAlmacen InsertarLogsAlmacen(AlmacenVM model, int? idIngreso = null)
        {
            try
            {
                using (var transaction = context.Database.BeginTransaction())
                {
                    var i = model.almacenLista.First();
                    model.almacen = context.Almacen.Single(x => x.IdAlmacen == i.IdAlmacen);

                    DateTime hoy = DateTime.Today;
                    DateTime mañana = hoy.AddDays(1);

                    // obtener última secuencia del día (por rango)
                    int ultimaSecuencia = context.LogsAlmacen.Where(x => x.Fecha >= hoy && x.Fecha < mañana).Max(x => (int?)x.SecuenciaDia) ?? 0;

                    int nuevaSecuencia = ultimaSecuencia + 1;

                    // Insertar log
                    LogsAlmacen log = new LogsAlmacen
                    {
                        Fecha = model.almacen.Fecha,
                        IdSolicitante = model.almacen.IdSolicitante,
                        IdAlmacenista = model.almacen.IdAlmacenista,
                        IdMovimiento = model.almacen.IdEstatus,
                        SecuenciaDia = nuevaSecuencia,
                        Folio = $"{hoy:yyyyMMdd}-{nuevaSecuencia:D4}",
                        IdIngreso = idIngreso,
                        RazonUso = model.almacen.RazonUso
                    };
                    context.LogsAlmacen.Add(log);
                    context.SaveChanges();
                    transaction.Commit();
                    return log;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error al guardar el log de almacén: " + ex.Message, ex);
            }
        }
        public void InsertarLogsAlmacenProductos(AlmacenVM model)
        {
            try
            {
                using (var transaction = context.Database.BeginTransaction())
                {
                    
                    foreach (Almacen a in model.almacenLista)
                    {
                        LogsAlmacenProductos logProducto = new LogsAlmacenProductos
                        {
                            IdLogsAlmacen = model.logsAlmacen.IdLogsAlmacen,
                            IdProducto = a.IdProducto,
                            SerialKey = a.SerialNumber
                        };
                        context.LogsAlmacenProductos.Add(logProducto);
                    }
                    context.SaveChanges();
                    transaction.Commit();
                }
            }
            catch (Exception ex)
            {
                // Si ocurre un error, la transacción se revierte automáticamente al salir del using
                throw new Exception("Error al guardar los logs de almacén: " + ex.Message, ex);
            }

        }

        public List<LogsAlmacen> SelectByIdIngresoDescending(int idIngreso)
        {
            try
            {
                return context.LogsAlmacen
                    .Where(l => l.IdIngreso == idIngreso)
                    .OrderByDescending(l => l.SecuenciaDia)
                    .ToList();
            }
            catch
            {
                return new List<LogsAlmacen>();
            }
        }

        /// <summary>
        /// Borra el folio de LogsAlmacen (y sus LogsAlmacenProductos) solo si sigue siendo
        /// la secuencia máxima del día para esa fecha. Si ya se generó un folio posterior,
        /// no se borra (dejaría un hueco en la secuencia) y se retorna false.
        /// </summary>
        public bool EliminarLogsAlmacenSiEsElUltimo(int idLogsAlmacen)
        {
            try
            {
                var log = context.LogsAlmacen.Find(idLogsAlmacen);
                if (log == null) return true; // nada que borrar

                DateTime hoy = log.Fecha.Date;
                DateTime mañana = hoy.AddDays(1);

                int maxSecuencia = context.LogsAlmacen
                    .Where(x => x.Fecha >= hoy && x.Fecha < mañana)
                    .Max(x => (int?)x.SecuenciaDia) ?? 0;

                if (log.SecuenciaDia != maxSecuencia)
                {
                    return false; // ya no es el último folio del día, no se puede borrar sin dejar hueco
                }

                var detalles = context.LogsAlmacenProductos.Where(p => p.IdLogsAlmacen == idLogsAlmacen).ToList();
                context.LogsAlmacenProductos.RemoveRange(detalles);
                context.LogsAlmacen.Remove(log);
                context.SaveChanges();

                return true;
            }
            catch (Exception ex)
            {
                throw new Exception("Error al eliminar el log de almacén: " + ex.Message, ex);
            }
        }
    }
}
