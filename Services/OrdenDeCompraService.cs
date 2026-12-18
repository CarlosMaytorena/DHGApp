using AgricolaDH_GApp.Controllers.Admin;
using AgricolaDH_GApp.DataAccess;
using AgricolaDH_GApp.Models;
using AgricolaDH_GApp.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AgricolaDH_GApp.Services.Admin
{
    public class OrdenDeCompraService
    {
        private readonly AppDbContext context;

        public OrdenDeCompraService(AppDbContext _ctx)
        {
            context = _ctx;
        }

        public List<OrdenDeCompraTable> SelectRequisiciones()
        {
            List<OrdenDeCompraTable> requisicionList;

            try
            {

                requisicionList = context.OrdenDeCompraTable.FromSqlRaw("exec SP_SelectRequisiciones").AsNoTracking().ToList();

            }
            catch
            {
                requisicionList = new List<OrdenDeCompraTable>();
            }

            return requisicionList;
        }

        public List<OrdenDeCompraTable> SelectOrdenDeCompraTableList(int IdOrdenDeCompraStatus, int IdUsuario, int LimiteDeSemanas = 0)
        {
            List<OrdenDeCompraTable> ordenDeCompraList;

            try
            {
                ordenDeCompraList = context.OrdenDeCompraTable.FromSqlRaw("exec SP_SelectOrdenDeCompraTable @IdOrdenDeCompraStatus, @IdUsuario, @LimiteDeSemanas",
                    new SqlParameter("@IdOrdenDeCompraStatus", IdOrdenDeCompraStatus),
                    new SqlParameter("@IdUsuario", IdUsuario),
                    new SqlParameter("@LimiteDeSemanas", LimiteDeSemanas)
                    ).AsNoTracking().ToList();

            }
            catch
            {
                ordenDeCompraList = new List<OrdenDeCompraTable>();
            }

            return ordenDeCompraList;
        }

        /// <summary>
        /// Órdenes cerradas para las pestañas "Cerradas" (Requisiciones e Ingresos).
        /// El límite de semanas se aplica sobre FechaAceptacion (no sobre la fecha de
        /// creación, que es lo que filtra el SP). Registros previos sin FechaAceptacion
        /// usan FechaOrdenDeCompra. semanas = 0 => sin filtro.
        /// </summary>
        public List<OrdenDeCompraTable> SelectOrdenesCerradas(int IdUsuario, int semanas)
        {
            List<OrdenDeCompraTable> cerradas = SelectOrdenDeCompraTableList(OrdenDeCompraStatusEnumerators.Cerrado, IdUsuario, 0);

            if (semanas <= 0 || cerradas.Count == 0)
            {
                return cerradas;
            }

            try
            {
                DateTime limite = DateTime.Now.Date.AddDays(-7 * semanas);

                HashSet<int> idsEnRango = context.OrdenesDeCompra
                    .Where(o => o.IdOrdenDeCompraStatus == OrdenDeCompraStatusEnumerators.Cerrado
                        && (o.FechaAceptacion ?? o.FechaOrdenDeCompra) >= limite)
                    .Select(o => o.IdOrdenDeCompra)
                    .ToHashSet();

                return cerradas.Where(o => idsEnRango.Contains(o.IdOrdenDeCompra)).ToList();
            }
            catch
            {
                return new List<OrdenDeCompraTable>();
            }
        }

        public OrdenDeCompraTable SelectOrdenDeCompra(int IdOrdenDeCompra)
        {
            OrdenDeCompraTable ordenDeCompra;

            try
            {

                ordenDeCompra = context.OrdenDeCompraTable.FromSqlRaw("exec SP_SelectOrdenDeCompraTableById @IdOrdenDeCompra",
                    new SqlParameter("@IdOrdenDeCompra", IdOrdenDeCompra)).AsNoTracking().ToList().FirstOrDefault();

            }
            catch
            {
                ordenDeCompra = new OrdenDeCompraTable();
            }

            return ordenDeCompra;
        }

        public List<ProductoOrdenar> SelectProductosOrdenar(int IdOrdenDeCompra)
        {
            List<ProductoOrdenar> productosOrdenar;

            try
            {
                productosOrdenar = context.ProductosOrdenar.Where(m => m.IdOrdenDeCompra == IdOrdenDeCompra).ToList();

                var idsFactura = productosOrdenar.Where(p => p.IdFacturaOrigen.HasValue).Select(p => p.IdFacturaOrigen!.Value).Distinct().ToList();
                if (idsFactura.Count > 0)
                {
                    var fechas = context.Facturas.Where(f => idsFactura.Contains(f.IdFactura)).ToDictionary(f => f.IdFactura, f => f.FechaCarga);
                    foreach (var p in productosOrdenar.Where(p => p.IdFacturaOrigen.HasValue))
                    {
                        p.FechaFacturaOrigen = fechas.TryGetValue(p.IdFacturaOrigen!.Value, out var f) ? f : null;
                    }
                }
            }
            catch
            {
                productosOrdenar = new List<ProductoOrdenar>();
            }

            return productosOrdenar;
        }

        public ProductoOrdenar SelectProductoOrdenar(int IdProductoOrdenar)
        {
            ProductoOrdenar productoOrdenar;

            try
            {
                productoOrdenar = context.ProductosOrdenar.Find(IdProductoOrdenar);
            }
            catch
            {
                productoOrdenar = new ProductoOrdenar();
            }

            return productoOrdenar;
        }

        public List<ProductoOrdenarSelected> SelectProductosOrdenarSelected(int IdOrdenDeCompra)
        {
            List<ProductoOrdenarSelected> productosOrdenar;

            try
            {
                productosOrdenar = context.ProductoOrdenarSelected.FromSqlRaw("exec SP_SelectProductoOrdenarByIdOrdenDeCompra @IdOrdenDeCompra",
                    new SqlParameter("@IdOrdenDeCompra", IdOrdenDeCompra)).ToList();

                // Renglones que agregó la carga de una factura (el SP no regresa IdFacturaOrigen).
                var origen = (from po in context.ProductosOrdenar
                              join f in context.Facturas on po.IdFacturaOrigen equals f.IdFactura
                              where po.IdOrdenDeCompra == IdOrdenDeCompra
                              select new { po.IdProductoOrdenar, f.FechaCarga })
                             .ToDictionary(x => x.IdProductoOrdenar, x => x.FechaCarga);
                foreach (var p in productosOrdenar)
                {
                    if (origen.TryGetValue(p.IdProductoOrdenar, out var fecha))
                    {
                        p.FechaFacturaOrigen = fecha;
                    }
                }
            }
            catch
            {
                productosOrdenar = new List<ProductoOrdenarSelected>();
            }

            return productosOrdenar;
        }

        public OrdenDeCompra SelectRequisicion(int IdRequisicion)
        {
            OrdenDeCompra requisicion;

            try
            {
                requisicion = context.OrdenesDeCompra.Find(IdRequisicion);
            }
            catch
            {
                requisicion = new OrdenDeCompra();
            }

            return requisicion;
        }

        public int InsertRequisicion(OrdenDeCompra requisicion)
        {
            int res = 0;

            try
            {
                context.OrdenesDeCompra.Add(requisicion);
                context.SaveChanges();

                res = requisicion.IdOrdenDeCompra; // Yes it's here
            }
            catch (Exception ex)
            {
                res = -1;
            }

            return res;

        }

        public int InsertProductoOrdenar(ProductoOrdenar productoOrdenar)
        {
            int res = 0;

            try
            {
                context.ProductosOrdenar.Add(productoOrdenar);
                context.SaveChanges();
            }
            catch (Exception ex)
            {
                res = -1;
            }

            return res;

        }

        public int EliminarProductoOrdenar(int idProductoOrdenar)
        {
            int res = 0;

            try
            {
                var productoOrdenar = context.ProductosOrdenar.Find(idProductoOrdenar);
                if (productoOrdenar != null)
                {
                    context.ProductosOrdenar.Remove(productoOrdenar);
                    context.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                res = -1;
            }

            return res;
        }

        public int UpdateOrdenDeCompra(OrdenDeCompra ordenDeCompra)
        {
            int res = 0;

            try
            {
                context.OrdenesDeCompra.Update(ordenDeCompra);
                context.SaveChanges();
            }
            catch(Exception ex) 
            { 
                res = -1;
            }

            return res;
        }

        public int UpdateOrdenDeCompraStatus(int IdOrdenDeCompra, int IdOrdenDeCompraStatus)
        {
            int res = 0;

            OrdenDeCompra ordenDeCompra = new OrdenDeCompra() 
            {
                IdOrdenDeCompra = IdOrdenDeCompra, 
                IdOrdenDeCompraStatus = IdOrdenDeCompraStatus 
            };

            try
            {
                context.OrdenesDeCompra.Attach(ordenDeCompra);
                context.Entry(ordenDeCompra).Property(m => m.IdOrdenDeCompraStatus).IsModified = true;
                context.SaveChanges();
            }
            catch (Exception ex)
            {
                res = -1;
            }

            return res;
        }

        public int UpdateProductoOrdenar(ProductoOrdenar productoOrdenarUpdate)
        {
            int res = 0;

            try
            {

                context.ProductosOrdenar.Update(productoOrdenarUpdate);
                context.SaveChanges();
            }
            catch (Exception ex)
            {
                res = -1;
            }

            return res;
        }

        public int UpdateProductoOrdenarConFactura(ProductoOrdenarSelected productoOrdenarConFactura)
        {
            int res = 0;

            ProductoOrdenar productoOrdenar = new ProductoOrdenar()
            {
                IdProductoOrdenar = productoOrdenarConFactura.IdProductoOrdenar,
                Cantidad = productoOrdenarConFactura.Cantidad,
                Unidad = productoOrdenarConFactura.Unidad,
                Total = productoOrdenarConFactura.Total,
                PorRecibir = productoOrdenarConFactura.Cantidad,
                MonedaNacional = productoOrdenarConFactura.MonedaNacional
            };

            try
            {
                context.ProductosOrdenar.Attach(productoOrdenar);
                context.Entry(productoOrdenar).Property(m => m.Cantidad).IsModified = true;
                context.Entry(productoOrdenar).Property(m => m.Unidad).IsModified = true;
                context.Entry(productoOrdenar).Property(m => m.Total).IsModified = true;
                context.Entry(productoOrdenar).Property(m => m.PorRecibir).IsModified = true;
                context.Entry(productoOrdenar).Property(m => m.MonedaNacional).IsModified = true;

                context.SaveChanges();
            }
            catch (Exception ex)
            {
                res = -1;
            }

            return res;
        }

        public List<OrdenDeCompraTable> SelectOrdenDeCompraTableEnProceso(int IdUsuario, int LimiteDeSemanas = 0)
        {
            List<OrdenDeCompraTable> ordenDeCompraList;

            try
            {
                ordenDeCompraList = context.OrdenDeCompraTable.FromSqlRaw("exec SP_SelectOrdenDeCompraTableEnProceso @IdUsuario, @LimiteDeSemanas",
                    new SqlParameter("@IdUsuario", IdUsuario),
                    new SqlParameter("@LimiteDeSemanas", LimiteDeSemanas)
                    ).AsNoTracking().ToList();

            }
            catch
            {
                ordenDeCompraList = new List<OrdenDeCompraTable>();
            }

            return ordenDeCompraList;
        }

        public List<FacturaHistorial> SelectFacturasByIdOrdenDeCompra(int IdOrdenDeCompra)
        {
            List<FacturaHistorial> facturas;

            try
            {
                facturas = context.FacturaHistorial.FromSqlRaw("exec SP_SelectFacturasByIdOrdenDeCompra @IdOrdenDeCompra",
                    new SqlParameter("@IdOrdenDeCompra", IdOrdenDeCompra)).ToList();
            }
            catch
            {
                facturas = new List<FacturaHistorial>();
            }

            return facturas;
        }

        public List<ResumenFacturacionProducto> SelectResumenFacturacionByIdOrdenDeCompra(int IdOrdenDeCompra)
        {
            List<ResumenFacturacionProducto> resumen;

            try
            {
                resumen = context.ResumenFacturacionProducto.FromSqlRaw("exec SP_SelectResumenFacturacionByIdOrdenDeCompra @IdOrdenDeCompra",
                    new SqlParameter("@IdOrdenDeCompra", IdOrdenDeCompra)).ToList();
            }
            catch
            {
                resumen = new List<ResumenFacturacionProducto>();
            }

            return resumen;
        }

        public int InsertFactura(Factura factura, List<FacturaDetalle> detalles)
        {
            int res;

            try
            {
                context.Facturas.Add(factura);
                context.SaveChanges();

                foreach (var detalle in detalles)
                {
                    detalle.IdFactura = factura.IdFactura;
                    context.FacturaDetalle.Add(detalle);
                }
                context.SaveChanges();

                res = factura.IdFactura;
            }
            catch (Exception ex)
            {
                res = -1;
            }

            return res;
        }

        /// <summary>
        /// Guarda una factura junto con lo que no venía en la orden, todo en una transacción:
        /// - Estado "nuevo" con AgregarAlCatalogo: da de alta el producto en el catálogo.
        /// - Estado "catalogo" o producto recién dado de alta: lo agrega a la orden como renglón
        ///   nuevo (Cantidad = cantidad facturada, IdFacturaOrigen = esta factura). Si el producto
        ///   ya está en la orden, solo liga la factura a ese renglón.
        /// - Estado "nuevo" sin AgregarAlCatalogo: se guarda como gasto adicional (como antes).
        /// Regresa el IdFactura, o lanza InvalidOperationException con un mensaje para el usuario
        /// si algún dato del alta no es válido (no se guarda nada).
        /// </summary>
        public int GuardarFacturaConAltas(Factura factura, List<FacturaDetalleVM> lineas)
        {
            var orden = context.OrdenesDeCompra.Find(factura.IdOrdenDeCompra)
                ?? throw new InvalidOperationException("La orden de compra no existe.");

            using var transaction = context.Database.BeginTransaction();

            context.Facturas.Add(factura);
            context.SaveChanges();

            // Renglones de la orden por producto, para no duplicar si el producto ya está
            // (p. ej. dos conceptos del mismo producto en la misma factura).
            var renglonPorProducto = context.ProductosOrdenar
                .Where(po => po.IdOrdenDeCompra == factura.IdOrdenDeCompra)
                .ToList()
                .GroupBy(po => po.IdProducto)
                .ToDictionary(g => g.Key, g => g.First());

            // Altas hechas en esta factura, por clave de proveedor.
            var altasPorClave = new Dictionary<int, Producto>();

            foreach (var linea in lineas)
            {
                var detalle = new FacturaDetalle
                {
                    IdFactura = factura.IdFactura,
                    CantidadFacturada = linea.CantidadFacturada,
                    PrecioUnitario = linea.PrecioUnitario,
                    PrecioTotal = linea.PrecioTotal
                };

                Producto? producto = null;

                if (linea.Estado == FacturaDetalleVM.EstadoOrden && !linea.EsExtra && linea.IdProductoOrdenar.HasValue)
                {
                    detalle.IdProductoOrdenar = linea.IdProductoOrdenar;
                }
                else if (linea.Estado == FacturaDetalleVM.EstadoCatalogo && linea.IdProducto.HasValue)
                {
                    producto = context.Productos.Find(linea.IdProducto.Value)
                        ?? throw new InvalidOperationException($"El producto \"{linea.Producto}\" ya no existe en el catálogo.");
                }
                else if (linea.Estado == FacturaDetalleVM.EstadoNuevo && linea.AgregarAlCatalogo)
                {
                    producto = AltaProductoDesdeFactura(linea, orden.IdProveedor, altasPorClave);

                    // La cantidad en piezas depende del contenido capturado en el alta.
                    int cantidad = producto.CalculoAlterno && producto.Contenido > 0
                        ? Convert.ToInt32(linea.CantidadXml / producto.Contenido)
                        : Convert.ToInt32(linea.CantidadXml);
                    detalle.CantidadFacturada = cantidad;
                    detalle.PrecioUnitario = cantidad != 0 ? linea.PrecioTotal / cantidad : 0;
                }
                else
                {
                    detalle.DescripcionExtra = linea.Producto;
                }

                if (producto != null)
                {
                    if (!renglonPorProducto.TryGetValue(producto.IdProducto, out var renglon))
                    {
                        renglon = new ProductoOrdenar
                        {
                            IdOrdenDeCompra = factura.IdOrdenDeCompra,
                            IdProducto = producto.IdProducto,
                            Cantidad = detalle.CantidadFacturada,
                            PorRecibir = detalle.CantidadFacturada,
                            MonedaNacional = factura.MonedaNacional,
                            IdFacturaOrigen = factura.IdFactura
                        };
                        context.ProductosOrdenar.Add(renglon);
                        context.SaveChanges();
                        renglonPorProducto[producto.IdProducto] = renglon;
                    }
                    else if (renglon.IdFacturaOrigen == factura.IdFactura)
                    {
                        // Mismo producto en otro concepto de esta factura: suma a lo ordenado.
                        renglon.Cantidad += detalle.CantidadFacturada;
                        renglon.PorRecibir += detalle.CantidadFacturada;
                        context.SaveChanges();
                    }
                    detalle.IdProductoOrdenar = renglon.IdProductoOrdenar;
                }

                context.FacturaDetalle.Add(detalle);
            }

            context.SaveChanges();
            transaction.Commit();
            return factura.IdFactura;
        }

        private Producto AltaProductoDesdeFactura(FacturaDetalleVM linea, int idProveedor, Dictionary<int, Producto> altasPorClave)
        {
            // El nombre del producto es siempre el texto de la factura (no editable): con él se
            // reconoce el producto en futuras facturas.
            string nombre = (linea.Producto ?? "").Trim();
            string etiqueta = string.IsNullOrEmpty(nombre) ? linea.Producto : nombre;

            if (!int.TryParse((linea.ClaveProveedor ?? "").Trim(), out int clave) || clave <= 0)
                throw new InvalidOperationException($"\"{etiqueta}\": la clave del proveedor debe ser un número mayor a 0.");

            // El mismo producto nuevo en dos conceptos de la factura se da de alta una sola vez.
            if (altasPorClave.TryGetValue(clave, out var yaCreado))
                return yaCreado;

            if (string.IsNullOrEmpty(nombre)) throw new InvalidOperationException($"\"{etiqueta}\": falta el nombre del producto.");
            if (string.IsNullOrWhiteSpace(linea.NombreInterno)) throw new InvalidOperationException($"\"{etiqueta}\": falta el nombre interno.");
            if (string.IsNullOrWhiteSpace(linea.Compania)) throw new InvalidOperationException($"\"{etiqueta}\": falta la compañía.");
            if (string.IsNullOrWhiteSpace(linea.UnidadDeSKU)) throw new InvalidOperationException($"\"{etiqueta}\": falta la unidad SKU.");
            if (linea.Contenido == null || linea.Contenido <= 0) throw new InvalidOperationException($"\"{etiqueta}\": el contenido debe ser mayor a 0.");

            if (context.Productos.Any(p => p.ClaveProveedor == clave))
                throw new InvalidOperationException($"\"{etiqueta}\": ya existe un producto con la clave de proveedor {clave}.");
            if (context.Productos.Any(p => p.NombreProducto == nombre))
                throw new InvalidOperationException($"\"{etiqueta}\": ya existe un producto con ese nombre.");

            // Mismo esquema de PN que el alta en Admin › Productos (ProductoService.InsertProducto).
            int ultimoId = context.Productos.Max(p => (int?)p.IdProducto) ?? 0;
            var producto = new Producto
            {
                ClaveProveedor = clave,
                NombreProducto = nombre,
                NombreInterno = linea.NombreInterno!.Trim(),
                Compania = linea.Compania!.Trim(),
                UnidadDeVenta = (linea.UnidadDeVenta ?? "").Trim(),
                UnidadDeSKU = linea.UnidadDeSKU!.Trim(),
                Contenido = linea.Contenido.Value,
                CalculoAlterno = linea.CalculoAlterno,
                SKUInterno = (linea.SKUInterno ?? "").Trim(),
                Descripcion = (linea.Descripcion ?? "").Trim(),
                IdProveedor = idProveedor,
                PN = $"PN{(ultimoId + 1).ToString("D6")}"
            };
            context.Productos.Add(producto);
            context.UltimoProductoID.Add(new UltimoProductoID { LastBarcodeNumber = ultimoId + 1 });
            context.SaveChanges();

            altasPorClave[clave] = producto;
            return producto;
        }

        public int DeleteRequisiciones(int IdRequisicion)
        {
            int res = 0;

            try
            {
                OrdenDeCompra requisicion = context.OrdenesDeCompra.Find(IdRequisicion);

                context.OrdenesDeCompra.Remove(requisicion);
                context.SaveChanges();
            }
            catch (Exception ex)
            {
                res = -1;
            }

            return res;
        }
    }
}
