using AgricolaDH_GApp.Controllers.Admin;
using AgricolaDH_GApp.DataAccess;
using AgricolaDH_GApp.Models;
using AgricolaDH_GApp.ViewModels;
using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.Ajax.Utilities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.Win32;
using System.Web.WebPages;

namespace AgricolaDH_GApp.Services.Admin
{
    public class EgresoService
    {
        private readonly AppDbContext context;
        private readonly BlobStorageService _blobStorageService;

        public EgresoService(AppDbContext _ctx, BlobStorageService blobStorageService)
        {
            context = _ctx;
            _blobStorageService = blobStorageService;
        }

        /// <summary>
        /// Mostrar datos de tabla principal de Almacen
        /// </summary>
        /// <returns></returns>
        public List<Egreso> SelectEgresos()
        {
            List<Egreso> egresosList;
            try
            {
                egresosList = context.Egresos.ToList();

                //Extra Fields
                foreach(Egreso item in egresosList)
                {
                    item.Producto = context.Productos.FirstOrDefault(x => x.IdProducto.Equals(item.IdProducto)).NombreProducto;
                    item.Solicitante = context.Usuarios.FirstOrDefault(x => x.IdUsuario.Equals(item.IdSolicitante)).Username;
                    //item.SerialNumber = context.Almacen.FirstOrDefault(x => x.IdAlmacen.Equals(item.IdAlmacen)).SerialNumber;
                    item.PathAntes = context.Evidencia.FirstOrDefault(x => x.IdEvidencia.Equals(item.IdEvidencia)).PathAntes;
                    item.PathDespues = context.Evidencia.FirstOrDefault(x => x.IdEvidencia.Equals(item.IdEvidencia)).PathDespues;
                }
            }
            catch
            {
                egresosList = new List<Egreso>();
            }
            return egresosList;
        }

        /// <summary>
        /// Egresos entre dos fechas (por la fecha del egreso), agrupados por folio.
        /// Los egresos anteriores a los folios (sin IdLogsEgresos) salen uno por renglón.
        /// Una sola consulta en lugar de varias por renglón.
        /// </summary>
        public List<EgresoFolioVM> SelectEgresosPorFolio(DateTime desde, DateTime hasta)
        {
            DateTime inicio = desde.Date;
            DateTime fin = hasta.Date.AddDays(1);

            var filas = (
                from e in context.Egresos
                where e.Fecha >= inicio && e.Fecha < fin
                join l in context.LogsEgresos on e.IdLogsEgresos equals (int?)l.IdLogsEgresos into lj
                from l in lj.DefaultIfEmpty()
                join p in context.Productos on e.IdProducto equals p.IdProducto into pj
                from p in pj.DefaultIfEmpty()
                join u in context.Usuarios on e.IdSolicitante equals u.IdUsuario into uj
                from u in uj.DefaultIfEmpty()
                join ev in context.Evidencia on e.IdEvidencia equals ev.IdEvidencia into evj
                from ev in evj.DefaultIfEmpty()
                select new
                {
                    e.IdEgreso,
                    e.IdLogsEgresos,
                    e.SerialNumber,
                    e.Fecha,
                    Folio = l != null ? l.Folio : null,
                    Comentarios = l != null ? l.Comentarios : null,
                    Producto = p != null ? p.NombreProducto : null,
                    Solicitante = u != null ? (u.Nombre ?? "") + " " + (u.ApellidoPaterno ?? "") : null,
                    PathAntes = ev != null ? ev.PathAntes : null,
                    PathDespues = ev != null ? ev.PathDespues : null
                }).AsNoTracking().ToList();

            return filas
                .GroupBy(f => f.IdLogsEgresos ?? -f.IdEgreso)
                .Select(g =>
                {
                    var f = g.First();
                    return new EgresoFolioVM
                    {
                        IdLogsEgresos = f.IdLogsEgresos,
                        Folio = f.Folio,
                        Fecha = g.Min(x => x.Fecha),
                        Solicitante = f.Solicitante,
                        Comentarios = f.Comentarios,
                        ConFotoAntes = g.Any(x => !string.IsNullOrEmpty(x.PathAntes)),
                        ConFotoDespues = g.Any(x => !string.IsNullOrEmpty(x.PathDespues)),
                        lineas = g.OrderBy(x => x.Producto).ThenBy(x => x.SerialNumber)
                            .Select(x => new EgresoLineaVM { IdEgreso = x.IdEgreso, SerialNumber = x.SerialNumber, Producto = x.Producto })
                            .ToList()
                    };
                })
                .OrderByDescending(x => x.Fecha)
                .ToList();
        }

        /// <summary>
        /// La lista de seriales llega del navegador: antes de egresar se confirma en la base
        /// que cada uno sigue Fuera, "en uso" y sin egreso previo.
        /// </summary>
        public bool SerialesDisponiblesParaEgreso(List<Almacen>? lista)
        {
            var seriales = (lista ?? new List<Almacen>())
                .Select(a => a.SerialNumber)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct()
                .ToList();
            if (seriales.Count == 0)
            {
                return false;
            }

            int disponibles = context.Almacen.Count(a => seriales.Contains(a.SerialNumber)
                && a.IdEstatus == AlmacenService.EstatusFuera && a.Uso);
            bool yaEgresado = context.Egresos.Any(e => seriales.Contains(e.SerialNumber));

            return disponibles == seriales.Count && !yaEgresado;
        }

        public void Generar(EgresosVM model, int IdLogsEgresos)
        {
            List<Egreso>egresos = new List<Egreso>();
            var serialNumbers = model.almacenLista.Select(a => a.SerialNumber).ToList();
            foreach (Almacen a in model.almacenLista)
            {
                egresos.Add(new Egreso
                {
                    IdAlmacen = a.IdAlmacen,
                    IdProducto = a.IdProducto,
                    Fecha = DateTime.Now,
                    SerialNumber = a.SerialNumber,
                    IdEvidencia = model.egreso.IdEvidencia,
                    IdSolicitante = model.egreso.IdSolicitante,
                    PathAntes = model.egreso.PathAntes,
                    PathDespues = model.egreso.PathDespues,
                    IdLogsEgresos = IdLogsEgresos

                });
            }
            context.Egresos.AddRange(egresos);

            // Eliminar todos los registros de Almacen en bloque
            var almacenes = context.Almacen.Where(x => serialNumbers.Contains(x.SerialNumber)).ToList();
            context.Almacen.RemoveRange(almacenes);

            // Actualizar evidencia
            var evidencia = context.Evidencia.FirstOrDefault(x => x.IdEvidencia == model.egreso.IdEvidencia);
            evidencia.PathAntes = model.egreso.PathAntes;
            evidencia.PathDespues = model.egreso.PathDespues;
            context.Evidencia.Update(evidencia);
            context.SaveChanges();
        }

        public Egreso SelectEgreso(int IdEgreso)
        {
            Egreso egreso;
            try
            {
                egreso = context.Egresos.Find(IdEgreso);
            }
            catch
            {
                egreso = null;
            }
            return egreso;
        }

        public Producto SelectProductoByName(string nombre)
        {
            Producto producto;
            try
            {
                producto = context.Productos.SingleOrDefault(a => a.NombreProducto == nombre);

            }
            catch
            {
                producto = null;
            }
            return new Producto();
        }

        public async Task<string> UploadFileAsync(EgresosVM model, string tipo)
        {
            IFormFile? file = tipo == "Antes" ? model.egreso.FileAntes : model.egreso.FileDespues;
            if (file == null || file.Length == 0)
            {
                throw new InvalidOperationException($"Falta la foto de evidencia {tipo}.");
            }

            string filename = $"{model.egreso.IdEvidencia}_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{tipo}{Path.GetExtension(file.FileName)}";
            await _blobStorageService.UploadFileAsync(file, filename);
            return filename;
        }
    }
 }

