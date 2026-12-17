using AgricolaDH_GApp.DataAccess;
using AgricolaDH_GApp.Models;
using AgricolaDH_GApp.Services.Admin;
using AgricolaDH_GApp.ViewModels;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using System.Xml;
using System.Xml.Serialization;

namespace AgricolaDH_GApp.Controllers
{
    public class SubirFacturaController : Controller
	{
		private readonly ILogger<RequisicionController> _logger;

		private readonly AppDbContext context;
        private ViewRenderService renderService;
		private OrdenDeCompraService ordenDeCompraService;

        public SubirFacturaController(ILogger<RequisicionController> logger, AppDbContext _ctx, ViewRenderService _renderService, OrdenDeCompraService _ordenDeCompraService)
		{
			_logger = logger;
			context = _ctx;
            ordenDeCompraService = _ordenDeCompraService;
			renderService = _renderService;
		}

		[HttpGet]
		public IActionResult Index()
		{
            int idUsuario = Convert.ToInt32(HttpContext.Session.GetInt32("IdUsuario"));

            SubirFacturaVM model = new SubirFacturaVM();
			model.subirFacturaList = ordenDeCompraService.SelectOrdenDeCompraTableEnProceso(idUsuario);

			return PartialView("~/Views/SubirFactura/Index.cshtml", model);
		}

        [HttpPost]
        public IActionResult SubirFactura(int IdOrdenDeCompra)
        {
            SubirFacturaVM model = CargarDetalleOrden(IdOrdenDeCompra);

            return PartialView("~/Views/SubirFactura/SubirFacturaForm.cshtml", model);
        }

        [HttpPost]
        public async Task<IActionResult> GuardarFactura(int IdOrdenDeCompra, bool? MonedaNacional, List<FacturaDetalleVM> facturaDetallePreview)
        {
            int idUsuario = Convert.ToInt32(HttpContext.Session.GetInt32("IdUsuario"));

            OrdenDeCompraTable ordenActual = ordenDeCompraService.SelectOrdenDeCompra(IdOrdenDeCompra);
            int res;

            if (ordenActual == null || ordenActual.IdOrdenDeCompraStatus == OrdenDeCompraStatusEnumerators.Cerrado)
            {
                res = -1;
            }
            else if (facturaDetallePreview == null || facturaDetallePreview.Count == 0)
            {
                res = -1;
            }
            else
            {
                Factura factura = new Factura()
                {
                    IdOrdenDeCompra = IdOrdenDeCompra,
                    MonedaNacional = MonedaNacional,
                    FechaCarga = DateTime.Now,
                    IdUsuarioCarga = idUsuario
                };

                try
                {
                    // Productos que no venían en la orden: se agregan como renglón nuevo y, si no
                    // existían en el catálogo, se dan de alta (ver GuardarFacturaConAltas).
                    ordenDeCompraService.GuardarFacturaConAltas(factura, facturaDetallePreview);
                    res = 0;
                }
                catch (InvalidOperationException ex)
                {
                    // Dato del alta inválido: no se guardó nada; el usuario corrige y reintenta
                    // sin perder la vista previa.
                    return Json(new { res = -2, msg = ex.Message });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error guardando factura de la orden {IdOrdenDeCompra}", IdOrdenDeCompra);
                    res = -1;
                }
            }

            SubirFacturaVM model = CargarDetalleOrden(IdOrdenDeCompra);

            return Json(new { res, url = await renderService.RenderViewToStringAsync("~/Views/SubirFactura/SubirFacturaForm.cshtml", model) });
        }

        [HttpPost]
        public async Task<ActionResult> UploadFileAsync(int IdOrdenDeCompra, IFormFile file)
        {
            int res = 0;

            SubirFacturaVM model = CargarDetalleOrden(IdOrdenDeCompra);

            try
            {

                // Validación básica
                if (file == null || file.Length == 0)
                {
                    return Json(new { res = -1, msg = "Archivo vacío o no recibido." });
                }

                XmlDocument doc = new XmlDocument();

                // ✅ Leer directo del stream (sin usar disco)
                using (var stream = file.OpenReadStream())
                {
                    doc.Load(stream);
                }

                var moneda = doc
                    .GetElementsByTagName("cfdi:Comprobante")
                    .Cast<XmlElement>()
                    .FirstOrDefault()?.GetAttribute("Moneda");

                model.monedaNacionalPreview = moneda == "MXN";

                List<FacturaDetalleVM> preview = new List<FacturaDetalleVM>();
                List<Producto> catalogo = context.Productos.ToList();

                foreach (XmlElement item in doc.GetElementsByTagName("cfdi:Concepto"))
                {
                    string descripcionOriginal = item.GetAttribute("Descripcion");
                    string descripcion = Regex.Replace(ReplaceDiacritics(descripcionOriginal.ToLower()), @"[^a-zA-Z0-9]", "");
                    string noIdentificacion = item.GetAttribute("NoIdentificacion");

                    ProductoOrdenarSelected productoEncontrado = null;
                    foreach (var productoOrdenar in model.productosOrdenar)
                    {
                        var productoOrdenarName = Regex.Replace(ReplaceDiacritics(productoOrdenar.Producto), @"[^a-zA-Z0-9]", "").ToLower();

                        bool matchDescripcion = !string.IsNullOrEmpty(descripcion) && descripcion == productoOrdenarName;
                        bool matchClaveProveedor = !string.IsNullOrEmpty(noIdentificacion) && int.TryParse(noIdentificacion, out int claveProveedor) && claveProveedor == productoOrdenar.ClaveProveedor;

                        if (matchDescripcion || matchClaveProveedor)
                        {
                            productoEncontrado = productoOrdenar;
                            break;
                        }
                    }

                    decimal cantidadFactura = Convert.ToDecimal(item.GetAttribute("Cantidad"));
                    decimal importe = Convert.ToDecimal(item.GetAttribute("Importe"));

                    if (productoEncontrado != null)
                    {
                        int cantidad = (!productoEncontrado.CalculoAlterno) ? Convert.ToInt32(cantidadFactura) : Convert.ToInt32(cantidadFactura / productoEncontrado.Contenido);

                        preview.Add(new FacturaDetalleVM()
                        {
                            IdProductoOrdenar = productoEncontrado.IdProductoOrdenar,
                            Producto = productoEncontrado.NombreDropdown,
                            EsExtra = false,
                            CantidadFacturada = cantidad,
                            PrecioUnitario = cantidad != 0 ? importe / cantidad : 0,
                            PrecioTotal = importe
                        });
                    }
                    else
                    {
                        // No está en la orden: buscarlo en todo el catálogo (misma regla de
                        // coincidencia: clave del proveedor o nombre normalizado).
                        Producto? enCatalogo = catalogo.FirstOrDefault(p =>
                            (!string.IsNullOrEmpty(noIdentificacion) && int.TryParse(noIdentificacion, out int clave) && clave == p.ClaveProveedor) ||
                            (!string.IsNullOrEmpty(descripcion) && descripcion == Regex.Replace(ReplaceDiacritics(p.NombreProducto ?? ""), @"[^a-zA-Z0-9]", "").ToLower()));

                        if (enCatalogo != null)
                        {
                            int cantidad = (!enCatalogo.CalculoAlterno || enCatalogo.Contenido == 0) ? Convert.ToInt32(cantidadFactura) : Convert.ToInt32(cantidadFactura / enCatalogo.Contenido);

                            preview.Add(new FacturaDetalleVM()
                            {
                                Estado = FacturaDetalleVM.EstadoCatalogo,
                                IdProducto = enCatalogo.IdProducto,
                                Producto = enCatalogo.NombreDropdown,
                                EsExtra = false,
                                CantidadXml = cantidadFactura,
                                CantidadFacturada = cantidad,
                                PrecioUnitario = cantidad != 0 ? importe / cantidad : 0,
                                PrecioTotal = importe
                            });
                        }
                        else
                        {
                            // No existe en el catálogo: se ofrece darlo de alta con los datos de la factura.
                            preview.Add(new FacturaDetalleVM()
                            {
                                Estado = FacturaDetalleVM.EstadoNuevo,
                                IdProductoOrdenar = null,
                                Producto = descripcionOriginal,
                                EsExtra = false,
                                CantidadXml = cantidadFactura,
                                CantidadFacturada = Convert.ToInt32(cantidadFactura),
                                PrecioUnitario = cantidadFactura != 0 ? importe / cantidadFactura : 0,
                                PrecioTotal = importe,
                                AgregarAlCatalogo = true,
                                ClaveProveedor = int.TryParse(noIdentificacion, out _) ? noIdentificacion : null,
                                ClaveDesdeFactura = int.TryParse(noIdentificacion, out _),
                                NombreProducto = descripcionOriginal,
                                UnidadDeVenta = item.GetAttribute("Unidad"),
                                Contenido = 1
                            });
                        }
                    }
                }

                model.facturaDetallePreview = preview;

            }
            catch(Exception ex)
            {
                _logger.LogError(ex, "Error procesando archivo");
                return Json(new { res = -1, msg = ex.Message });
            }


            return Json(new { res, url = await renderService.RenderViewToStringAsync("~/Views/SubirFactura/ProductosOrdenar.cshtml", model) });

        }

        private SubirFacturaVM CargarDetalleOrden(int IdOrdenDeCompra)
        {
            SubirFacturaVM model = new SubirFacturaVM();

            model.ordenDeCompra = ordenDeCompraService.SelectOrdenDeCompra(IdOrdenDeCompra);
            model.productosOrdenar = ordenDeCompraService.SelectProductosOrdenarSelected(IdOrdenDeCompra);
            model.historialFacturas = ordenDeCompraService.SelectFacturasByIdOrdenDeCompra(IdOrdenDeCompra);
            model.resumenFacturacion = ordenDeCompraService.SelectResumenFacturacionByIdOrdenDeCompra(IdOrdenDeCompra);

            return model;
        }

        static string ReplaceDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            // First, remove decomposable accents
            var normalizedString = text.Normalize(NormalizationForm.FormD);
            var stringBuilder = new StringBuilder();

            foreach (var c in normalizedString)
            {
                var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            string result = stringBuilder.ToString().Normalize(NormalizationForm.FormC);

            // Handle special letters that don't decompose automatically
            result = result
                .Replace('ł', 'l')
                .Replace('Ł', 'L')
                .Replace('đ', 'd')
                .Replace('Đ', 'D')
                .Replace('ø', 'o')
                .Replace('Ø', 'O')
                .Replace('ß', 's'); // or "ss" if you prefer

            return result;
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
	}
}
