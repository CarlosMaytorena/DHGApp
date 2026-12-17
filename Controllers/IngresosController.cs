using AgricolaDH_GApp.DataAccess;
using AgricolaDH_GApp.Models;
using AgricolaDH_GApp.Services;
using AgricolaDH_GApp.Services.Admin;
using AgricolaDH_GApp.ViewModels;
using Microsoft.Ajax.Utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace AgricolaDH_GApp.Controllers
{
    public class IngresosController : Controller
    {
        private readonly ILogger<IngresosController> _logger;
        private readonly OrdenDeCompraService _ordenDeCompraService;
        private readonly AlmacenService _almacenService;
        private readonly ProductoService _productoService;
        private readonly SerialMapService _serialMapService;
        private readonly LogsAlmacenService _logsAlmacenService;
        private readonly IngresoService _ingresoService;
        private readonly AppDbContext _context;
        private readonly ComprobanteFirmaService _firmaService;

        public IngresosController(
            ILogger<IngresosController> logger,
            OrdenDeCompraService ordenDeCompraService,
            AlmacenService almacenService,
            ProductoService productoService,
            SerialMapService serialMapService,
            LogsAlmacenService logsAlmacenService,
            IngresoService ingresoService,
            AppDbContext context,
            ComprobanteFirmaService firmaService)
        {
            _logger = logger;
            _ordenDeCompraService = ordenDeCompraService;
            _almacenService = almacenService;
            _productoService = productoService;
            _serialMapService = serialMapService;
            _logsAlmacenService = logsAlmacenService;
            _ingresoService = ingresoService;
            _context = context;
            _firmaService = firmaService;
        }

        [HttpGet]
        public IActionResult Index(int closedWeeks = 2)
        {
            int idUsuario = Convert.ToInt32(HttpContext.Session.GetInt32("IdUsuario"));

            var model = new SubirFacturaVM
            {
                // Para Recibo: cualquier orden aceptada y no cerrada (ya no depende de factura ni de status exacto).
                subirFacturaList = _ordenDeCompraService.SelectOrdenDeCompraTableEnProceso(idUsuario, 0),
                // Cerradas: cierre manual desde Requisiciones (status Cerrado). El parámetro viene del dropdown (1, 2 o 0 = sin filtro)
                // y se aplica sobre la fecha de aceptación de la orden.
                ordenesCerradas = _ordenDeCompraService.SelectOrdenesCerradas(idUsuario, closedWeeks)
            };

            ViewBag.ClosedWeeks = closedWeeks; // para que el dropdown recuerde el valor
            return PartialView("~/Views/Ingresos/Index.cshtml", model);
        }

        [HttpPost]
        public IActionResult RealizarIngreso(int idOrdenDeCompra)
        {
            var model = CargarFormularioIngreso(idOrdenDeCompra);
            model.productoList = _productoService.SelectProductos();

            return PartialView("~/Views/Ingresos/IngresoForm.cshtml", model);
        }

        private SubirFacturaVM CargarFormularioIngreso(int idOrdenDeCompra)
        {
            var ordenDeCompra = _ordenDeCompraService.SelectOrdenDeCompra(idOrdenDeCompra);
            var productosOrdenar = _ordenDeCompraService.SelectProductosOrdenarSelected(idOrdenDeCompra);

            var acumulados = _ingresoService.SelectCantidadRecibidaAcumulada(idOrdenDeCompra);

            // Precio unitario de la factura más reciente por producto, si alguna vez se subió una
            // (left join: no todos los productos tienen factura cargada).
            var preciosFactura = _ordenDeCompraService.SelectResumenFacturacionByIdOrdenDeCompra(idOrdenDeCompra)
                .Where(r => r.IdProductoOrdenar.HasValue)
                .ToDictionary(r => r.IdProductoOrdenar!.Value, r => r.PrecioUnitario);

            foreach (var producto in productosOrdenar)
            {
                producto.RecibidoAcumulado = acumulados.TryGetValue(producto.IdProductoOrdenar, out var cantidad) ? cantidad : 0;
                producto.PrecioUnitarioFactura = preciosFactura.TryGetValue(producto.IdProductoOrdenar, out var precio) ? precio : null;
            }

            return new SubirFacturaVM
            {
                ordenDeCompra = ordenDeCompra,
                productosOrdenar = productosOrdenar,
                soloLectura = ordenDeCompra != null && ordenDeCompra.IdOrdenDeCompraStatus == OrdenDeCompraStatusEnumerators.Cerrado,
                ingresosRegistrados = _ingresoService.SelectIngresosByOrden(idOrdenDeCompra)
            };
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        [HttpGet]
        public JsonResult GetProductBarcodeID(string nombreProducto, [FromServices] ProductoService productoService)
        {
            var producto = productoService.SelectProductoByName(nombreProducto);

            if (producto != null)
                return Json(new { success = true, barcodeID = producto.PN });

            return Json(new { success = false, message = "Producto no encontrado." });
        }

        [HttpPost]
        public IActionResult ActualizarPorRecibir([FromBody] List<ProductoRecibidoDTO> receivedProducts)
        {
            if (receivedProducts == null || receivedProducts.Count == 0)
                return Json(new { success = false });

            int idUsuario = Convert.ToInt32(HttpContext.Session.GetInt32("IdUsuario"));

            int idOrdenDeCompra = _ordenDeCompraService
                .SelectProductoOrdenar(receivedProducts[0].IdProductoOrdenar)?.IdOrdenDeCompra ?? 0;

            var orden = _ordenDeCompraService.SelectOrdenDeCompra(idOrdenDeCompra);

            if (orden == null || orden.IdOrdenDeCompraStatus == OrdenDeCompraStatusEnumerators.Cerrado)
            {
                return Json(new { success = false });
            }

            var orderNumber = orden.IdOrdenDeCompra.ToString();

            var ingreso = new Ingreso
            {
                IdOrdenDeCompra = idOrdenDeCompra,
                IdUsuario = idUsuario,
                Fecha = DateTime.Now
            };
            int res = _ingresoService.InsertIngreso(ingreso);
            if (res != 0)
            {
                return Json(new { success = false });
            }

            foreach (var item in receivedProducts)
            {
                if (item.Recibida <= 0) continue;

                var productoOrdenar = _ordenDeCompraService.SelectProductoOrdenar(item.IdProductoOrdenar);
                if (productoOrdenar == null) continue;

                var producto = _productoService.SelectProducto(productoOrdenar.IdProducto);
                if (producto == null) continue;

                _ingresoService.InsertIngresoDetalle(new IngresoDetalle
                {
                    IdIngreso = ingreso.IdIngreso,
                    IdOrdenDeCompra = idOrdenDeCompra,
                    IdProductoOrdenar = item.IdProductoOrdenar,
                    IdProducto = producto.IdProducto,
                    CantidadRecibida = item.Recibida
                });

                if (item.SerialesCortos == null || item.SerialesCortos.Count == 0) continue;

                // Modelo para Almacen y Logs
                AlmacenVM model = new AlmacenVM
                {
                    almacenLista = new List<Almacen>(),
                };

                foreach (var serial in item.SerialesCortos)
                {
                    try
                    {
                        _serialMapService.InsertSerial(
                            serialKey: (serial ?? string.Empty).ToUpperInvariant(),
                            orderNumber: orderNumber,
                            partNumber: producto.PN ?? string.Empty,
                            idIngreso: ingreso.IdIngreso
                        );
                        _almacenService.GuardarEnAlmacen(producto.IdProducto, serial, ingreso.IdIngreso);

                        // Registro de log en Almacen
                        Almacen a = _context.Almacen.
                            Single(x => x.IdProducto == producto.IdProducto && x.SerialNumber == serial);
                        model.almacenLista.Add(a);
                    }
                    catch (System.Exception ex)
                    {
                        // Ignore duplicates or log as needed
                        _logger.LogWarning(ex, "SerialMap insert failed for {SerialKey}", serial);
                    }
                }

                if (model.almacenLista.Count > 0)
                {
                    //Agregar logs
                    model.logsAlmacen = _logsAlmacenService.InsertarLogsAlmacen(model, ingreso.IdIngreso);
                    _logsAlmacenService.InsertarLogsAlmacenProductos(model);
                }
            }

            return Json(new { success = true, idIngreso = ingreso.IdIngreso });
        }

        [HttpPost]
        public IActionResult CancelarIngreso(int idIngreso)
        {
            int idUsuario = Convert.ToInt32(HttpContext.Session.GetInt32("IdUsuario"));

            var ingreso = _ingresoService.SelectIngreso(idIngreso);
            if (ingreso == null || ingreso.Cancelado)
            {
                return Json(new { success = false, message = "Ingreso no encontrado o ya cancelado." });
            }

            if (ingreso.IdUsuario != idUsuario)
            {
                return Json(new { success = false, message = "No autorizado para cancelar este ingreso." });
            }

            var ultimo = _ingresoService.SelectUltimoIngreso(ingreso.IdOrdenDeCompra);
            if (ultimo == null || ultimo.IdIngreso != idIngreso)
            {
                return Json(new { success = false, message = "Ya no se puede cancelar: se registraron otros movimientos después." });
            }

            if (_ingresoService.TieneSerialesFueraDeAlmacen(idIngreso))
            {
                return Json(new { success = false, message = "Ya no se puede cancelar: una o más unidades de este ingreso ya salieron del almacén o se egresaron." });
            }

            int res = _ingresoService.CancelarIngreso(idIngreso);
            return Json(new { success = res == 0 });
        }

        [HttpPost]
        public IActionResult AgregarProductoCatalogo([FromBody] AgregarProductoCatalogoRequest request)
        {
            var orden = _ordenDeCompraService.SelectOrdenDeCompra(request.IdOrdenDeCompra);
            if (orden == null || orden.IdOrdenDeCompraStatus == OrdenDeCompraStatusEnumerators.Cerrado)
            {
                return Json(new { success = false, message = "La orden está cerrada." });
            }

            var producto = _productoService.SelectProducto(request.IdProducto);
            if (producto == null)
            {
                return Json(new { success = false, message = "Producto no encontrado." });
            }

            var existente = _ordenDeCompraService.SelectProductosOrdenar(request.IdOrdenDeCompra)
                .FirstOrDefault(p => p.IdProducto == request.IdProducto);

            if (existente == null)
            {
                var nuevo = new ProductoOrdenar
                {
                    IdOrdenDeCompra = request.IdOrdenDeCompra,
                    IdProducto = request.IdProducto,
                    Cantidad = 0,
                    PorRecibir = 0
                };
                _ordenDeCompraService.InsertProductoOrdenar(nuevo);
            }

            var model = CargarFormularioIngreso(request.IdOrdenDeCompra);
            model.productoList = _productoService.SelectProductos();
            AplicarCapturaPrevia(model, request.CapturaPrevia);

            return PartialView("~/Views/Ingresos/IngresoForm.cshtml", model);
        }

        [HttpPost]
        public IActionResult EliminarProductoCatalogo([FromBody] EliminarProductoCatalogoRequest request)
        {
            var orden = _ordenDeCompraService.SelectOrdenDeCompra(request.IdOrdenDeCompra);
            if (orden == null || orden.IdOrdenDeCompraStatus == OrdenDeCompraStatusEnumerators.Cerrado)
            {
                return Json(new { success = false, message = "La orden está cerrada." });
            }

            var productoOrdenar = _ordenDeCompraService.SelectProductoOrdenar(request.IdProductoOrdenar);
            var acumulado = _ingresoService.SelectCantidadRecibidaAcumulada(request.IdOrdenDeCompra);
            bool recibidoAlgo = acumulado.TryGetValue(request.IdProductoOrdenar, out var cantidad) && cantidad > 0;

            // Solo se puede quitar una línea que nunca se ordenó formalmente (Cantidad=0,
            // agregada desde catálogo) y que tampoco tiene ningún ingreso registrado.
            if (productoOrdenar == null || productoOrdenar.IdOrdenDeCompra != request.IdOrdenDeCompra ||
                productoOrdenar.Cantidad != 0 || recibidoAlgo)
            {
                return Json(new { success = false, message = "Este producto ya no se puede quitar." });
            }

            _ordenDeCompraService.EliminarProductoOrdenar(request.IdProductoOrdenar);

            var model = CargarFormularioIngreso(request.IdOrdenDeCompra);
            model.productoList = _productoService.SelectProductos();
            AplicarCapturaPrevia(model, request.CapturaPrevia);

            return PartialView("~/Views/Ingresos/IngresoForm.cshtml", model);
        }

        private static void AplicarCapturaPrevia(SubirFacturaVM model, List<CapturaPreviaDTO>? capturaPrevia)
        {
            if (capturaPrevia == null || capturaPrevia.Count == 0) return;

            var valores = capturaPrevia.ToDictionary(c => c.IdProductoOrdenar, c => c.Cantidad);
            foreach (var producto in model.productosOrdenar)
            {
                if (valores.TryGetValue(producto.IdProductoOrdenar, out var cantidad))
                {
                    producto.CantidadCapturada = cantidad;
                }
            }
        }

        /// <summary>
        /// Comprobante imprimible de un ingreso (mismo formato que la impresión de requisición).
        /// Muestra lo recibido en ese movimiento y el acumulado/pendiente al momento del ingreso.
        /// </summary>
        [HttpGet]
        [Authorize(AuthenticationSchemes = "CookieAuth")]
        public IActionResult ImprimirIngreso(int idIngreso)
        {
            var model = ArmarComprobanteIngreso(idIngreso);
            if (model == null)
            {
                return NotFound();
            }

            if (model.codigoVerificacion != null)
            {
                model.urlVerificacion = Url.Action("VerificarComprobante", "Ingresos",
                    new { id = idIngreso, c = model.codigoVerificacion }, Request.Scheme);
            }

            return View("~/Views/Ingresos/IngresoPrint.cshtml", model);
        }

        /// <summary>
        /// Verifica un comprobante impreso (desde el QR o capturando folio y código).
        /// Solo para usuarios de DH&G con sesión iniciada.
        /// </summary>
        [HttpGet]
        [Authorize(AuthenticationSchemes = "CookieAuth")]
        public IActionResult VerificarComprobante(int? id, string? c)
        {
            var vm = new VerificacionComprobanteVM { idIngreso = id, codigo = c };

            if (id == null || string.IsNullOrWhiteSpace(c))
            {
                return View("~/Views/Ingresos/VerificarComprobante.cshtml", vm);
            }

            if (!_firmaService.Disponible)
            {
                vm.resultado = "nodisponible";
                return View("~/Views/Ingresos/VerificarComprobante.cshtml", vm);
            }

            var comprobante = ArmarComprobanteIngreso(id.Value);
            if (comprobante == null)
            {
                vm.resultado = "noencontrado";
            }
            else if (comprobante.ingreso.Cancelado)
            {
                // El detalle de un ingreso cancelado se borra, así que su firma ya no se puede
                // recalcular; basta con avisar que ese movimiento no es vigente.
                vm.resultado = "cancelado";
                vm.comprobante = comprobante;
            }
            else if (ComprobanteFirmaService.CodigoCoincide(comprobante.codigoVerificacion, c))
            {
                vm.resultado = "valido";
                vm.comprobante = comprobante;
            }
            else
            {
                vm.resultado = "invalido";
            }

            return View("~/Views/Ingresos/VerificarComprobante.cshtml", vm);
        }

        private ComprobanteIngresoVM? ArmarComprobanteIngreso(int idIngreso)
        {
            var ingreso = _ingresoService.SelectIngreso(idIngreso);
            if (ingreso == null)
            {
                return null;
            }

            var model = new ComprobanteIngresoVM
            {
                ingreso = ingreso,
                ordenDeCompra = _ordenDeCompraService.SelectOrdenDeCompra(ingreso.IdOrdenDeCompra) ?? new OrdenDeCompraTable(),
                recibio = _context.Usuarios
                    .Where(u => u.IdUsuario == ingreso.IdUsuario)
                    .Select(u => u.Nombre + " " + u.ApellidoPaterno)
                    .FirstOrDefault() ?? "",
                folios = _logsAlmacenService.SelectByIdIngresoDescending(idIngreso)
                    .OrderBy(l => l.SecuenciaDia)
                    .Select(l => l.Folio ?? "")
                    .Where(f => f != "")
                    .ToList()
            };

            // Un ingreso cancelado ya no tiene detalle (CancelarIngreso lo borra); la vista
            // muestra solo el encabezado con la leyenda CANCELADO.
            if (!ingreso.Cancelado)
            {
                var detalleIngreso = _ingresoService.SelectDetalleIngreso(idIngreso);
                model.codigoVerificacion = _firmaService.CodigoIngreso(ingreso, detalleIngreso);

                var detalle = detalleIngreso
                    .GroupBy(d => d.IdProductoOrdenar)
                    .ToDictionary(g => g.Key, g => g.Sum(d => d.CantidadRecibida));
                var acumulado = _ingresoService.SelectCantidadRecibidaAcumuladaHasta(ingreso.IdOrdenDeCompra, idIngreso);

                model.lineas = _ordenDeCompraService.SelectProductosOrdenarSelected(ingreso.IdOrdenDeCompra)
                    .Where(p => detalle.ContainsKey(p.IdProductoOrdenar))
                    .Select(p => new ComprobanteIngresoLinea
                    {
                        Producto = p.NombreDropdown,
                        Ordenado = p.Cantidad,
                        RecibidoEnEsteIngreso = detalle[p.IdProductoOrdenar],
                        AcumuladoAlMomento = acumulado.TryGetValue(p.IdProductoOrdenar, out var a) ? a : 0
                    })
                    .ToList();
            }

            return model;
        }

        [HttpPost]
        public IActionResult VerOrden(int idOrdenDeCompra)
        {
            var model = CargarFormularioIngreso(idOrdenDeCompra);
            if (!model.soloLectura)
            {
                model.productoList = _productoService.SelectProductos();
            }

            return PartialView("~/Views/Ingresos/IngresoForm.cshtml", model);
        }
    }
}