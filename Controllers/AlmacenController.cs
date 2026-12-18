using AgricolaDH_GApp.DataAccess;
using AgricolaDH_GApp.Models;
using AgricolaDH_GApp.Services;
using AgricolaDH_GApp.Services.Admin;
using AgricolaDH_GApp.ViewModels;
using Antlr.Runtime.Tree;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using System.Diagnostics;
using System.Security.Cryptography.Xml;
using System.Xml;

namespace AgricolaDH_GApp.Controllers
{
	public class AlmacenController : Controller
	{
        private AlmacenVM model = new AlmacenVM();
        private readonly ILogger<AlmacenController> _logger;

        private readonly AppDbContext context;
		private AlmacenService almacenService;
        private ViewRenderService renderService;
        private UsuarioService usuarioService;
        private ProductoService productoService;
        private LogsAlmacenService logsAlmacenService;
        private readonly ComprobanteFirmaService firmaService;

        public AlmacenController(
            ILogger<AlmacenController> logger,
            AppDbContext _ctx,
            ViewRenderService _renderService,
            AlmacenService _almacenService,
            UsuarioService _usuarioService,
            ProductoService _productoService,
            LogsAlmacenService _logsAlmacenService,
            ComprobanteFirmaService _firmaService
            )
		{
			_logger = logger;
			almacenService = _almacenService;
            context = _ctx;
            renderService = _renderService;
            usuarioService = _usuarioService;
            productoService = _productoService;
            logsAlmacenService = _logsAlmacenService;
            firmaService = _firmaService;
        }

        private void InicializarSesionUsuario(AlmacenVM model)
        {
            int? idUsuario = HttpContext.Session.GetInt32("IdUsuario");
            int? idRol = HttpContext.Session.GetInt32("IdRol");

            // Listas comunes
            model.usuariosList = usuarioService.SelectUsuarios();
            // Solicitante de Entrada/Salida: solo Ingenieros y Administradores.
            model.ingenieroList = usuarioService.SelectUsuariosByIdRol(RolEnumerators.Ingeniero)
                .Concat(usuarioService.SelectUsuariosByIdRol(RolEnumerators.Administrador))
                .GroupBy(u => u.IdUsuario).Select(g => g.First())
                .OrderBy(u => u.NombreCompleto)
                .ToList();

            // Datos del usuario en sesión
            model.almacen.IdAlmacenista = idUsuario ?? 0;
            model.almacen.esAutorizado = idRol == RolEnumerators.Administrador;
        }

        [HttpGet]
		public IActionResult Index()
        {
            model.almacenLista = almacenService.SelectAlmacen();
            return PartialView("~/Views/Almacen/Index.cshtml", model);
		}
        [HttpGet]
        public IActionResult Entrada()
        {
            InicializarSesionUsuario(model);
            model.sourceView = "Entrada";
            return PartialView("~/Views/Almacen/Entrada.cshtml", model);
        }

        [HttpGet]
        public IActionResult Salida()
        {
            InicializarSesionUsuario(model);
            model.sourceView = "Salida";
            return PartialView("~/Views/Almacen/Salida.cshtml", model);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AltaAlmacen(AlmacenVM model, string? password)
        {
            return RegistrarMovimiento(model, password, almacenService.Entrada);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult BajaAlmacen(AlmacenVM model, string? password)
        {
            return RegistrarMovimiento(model, password, almacenService.Salida);
        }

        /// <summary>
        /// Entrada y Salida exigen la contraseña de quien pide el movimiento (el solicitante),
        /// validada aquí mismo antes de tocar el almacén.
        /// </summary>
        private IActionResult RegistrarMovimiento(AlmacenVM model, string? password, Action<AlmacenVM> aplicar)
        {
            InicializarSesionUsuario(model);

            int idSolicitante = model.almacen.IdSolicitante ?? 0;
            bool solicitanteValido = context.Usuarios.Any(u => u.IdUsuario == idSolicitante &&
                (u.IdRol == RolEnumerators.Ingeniero || u.IdRol == RolEnumerators.Administrador));
            if (!solicitanteValido)
            {
                return BadRequest(new { tipo = "error", message = "El solicitante debe ser Ingeniero o Administrador." });
            }

            bool passwordValida = idSolicitante > 0 && !string.IsNullOrEmpty(password) &&
                context.Usuarios.Any(u => u.IdUsuario == idSolicitante && u.Password == password);
            if (!passwordValida)
            {
                return BadRequest(new { tipo = "password", message = "Contraseña del solicitante incorrecta." });
            }

            try
            {
                aplicar(model);
                model.logsAlmacen = logsAlmacenService.InsertarLogsAlmacen(model);
                logsAlmacenService.InsertarLogsAlmacenProductos(model);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { tipo = "error", message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al registrar movimiento de almacén");
                return BadRequest(new { tipo = "error", message = "Hubo un error al registrar el movimiento." });
            }
            return Ok(new { message = "Movimiento generado." });
        }

        [HttpPost]
        public IActionResult AgregarProductoLista(AlmacenVM model)
        {
            try
            {
                InicializarSesionUsuario(model);

                // Escáner: serial real. Admin tecleando: puede usar el texto impreso en la etiqueta.
                string capturado = SerialEtiqueta.Normalizar(model.almacen?.SerialNumber);
                string? serial = capturado == "" ? null
                    : SerialEtiqueta.Resolver(context, capturado, model.almacen!.esAutorizado);
                bool esSalida = model.sourceView == "Salida";

                if (capturado == "")
                {
                    // Enter sin texto: no hay nada que agregar.
                }
                else if (serial == null)
                {
                    model.avisoEscaneo = $"No se encontró la etiqueta {capturado}.";
                }
                else if (model.almacenLista.Exists(x => x.SerialNumber == serial))
                {
                    model.avisoEscaneo = "Esa etiqueta ya está en la lista.";
                }
                else
                {
                    Almacen a = context.Almacen.First(x => x.SerialNumber == serial);
                    int estatusRequerido = esSalida ? AlmacenService.EstatusAlmacen : AlmacenService.EstatusFuera;
                    if (a.IdEstatus != estatusRequerido)
                    {
                        model.avisoEscaneo = esSalida
                            ? "Esa etiqueta ya está fuera del almacén."
                            : "Esa etiqueta ya está en el almacén.";
                    }
                    else
                    {
                        Producto? p = context.Productos.FirstOrDefault(x => x.IdProducto == a.IdProducto);
                        a.NombreProducto = p?.NombreProducto;
                        a.Descripcion = p?.Descripcion;
                        a.Estatus = context.Estatus.Where(x => x.IdEstatus == a.IdEstatus).Select(x => x.NombreEstatus).FirstOrDefault();
                        model.almacenLista.Add(a);
                    model.ultimoAgregado = true;
                    }
                }

                if (model.almacen != null) model.almacen.SerialNumber = "";
                ModelState.Clear();

                return Ok(new
                {
                    message = "Producto agregado correctamente.",
                    model = model,
                    html = renderService.RenderViewToStringAsync("~/Views/Almacen/ListaProductos.cshtml", model).Result
                });
            }
            catch (Exception ex)
            {
                return BadRequest("Error al agregar producto: " + ex.Message);
            }
        }


        [HttpPost]
        public IActionResult EliminarProductoLista(AlmacenVM model)
        {
            try
            {
                InicializarSesionUsuario(model);

                if (model.almacenLista.Count > 0)
                    model.almacenLista.RemoveAt(model.almacenLista.Count - 1);

                return Ok(new
                {
                    message = "Producto eliminado correctamente.",
                    model = model,
                    html = renderService.RenderViewToStringAsync("~/Views/Almacen/ListaProductos.cshtml", model).Result
                });
            }
            catch (Exception ex)
            {
                return BadRequest("Error al eliminar producto: " + ex.Message);
            }
        }


        /// <summary>Pantalla de comprobantes: un renglón por folio (movimiento), filtrado por fecha.</summary>
        [HttpGet]
        public IActionResult Comprobantes(DateTime? desde, DateTime? hasta, string? tipo)
        {
            var vm = new ComprobantesAlmacenVM
            {
                Hasta = (hasta ?? DateTime.Today).Date,
                Desde = (desde ?? DateTime.Today.AddDays(-7)).Date,
                Tipo = tipo
            };
            if (vm.Desde > vm.Hasta)
            {
                (vm.Desde, vm.Hasta) = (vm.Hasta, vm.Desde);
            }

            vm.comprobantes = logsAlmacenService.SelectComprobantes(vm.Desde, vm.Hasta, tipo);
            return PartialView("~/Views/Almacen/Comprobantes.cshtml", vm);
        }

        /// <summary>
        /// Comprobante imprimible de un movimiento de almacén (mismo formato que el de Ingresos);
        /// se descarga en PDF con "Guardar como PDF" del diálogo de impresión.
        /// </summary>
        [HttpGet]
        [Authorize(AuthenticationSchemes = "CookieAuth")]
        public IActionResult ImprimirComprobante(int idLogsAlmacen)
        {
            var vm = ArmarComprobante(logsAlmacenService.SelectComprobante(idLogsAlmacen));
            if (vm == null)
            {
                return NotFound();
            }

            if (vm.codigoVerificacion != null)
            {
                vm.urlVerificacion = Url.Action("VerificarComprobante", "Almacen",
                    new { folio = vm.encabezado.Folio, c = vm.codigoVerificacion }, Request.Scheme);
            }
            return View("~/Views/Almacen/ComprobantePrint.cshtml", vm);
        }

        /// <summary>
        /// Verifica un comprobante de almacén impreso (desde el QR o capturando folio y código).
        /// Solo para usuarios de DH&G con sesión iniciada.
        /// </summary>
        [HttpGet]
        [Authorize(AuthenticationSchemes = "CookieAuth")]
        public IActionResult VerificarComprobante(string? folio, string? c)
        {
            var vm = new VerificacionComprobanteAlmacenVM { folio = folio?.Trim(), codigo = c };

            if (string.IsNullOrWhiteSpace(folio) || string.IsNullOrWhiteSpace(c))
            {
                return View("~/Views/Almacen/VerificarComprobante.cshtml", vm);
            }

            if (!firmaService.Disponible)
            {
                vm.resultado = "nodisponible";
                return View("~/Views/Almacen/VerificarComprobante.cshtml", vm);
            }

            var comprobante = ArmarComprobante(logsAlmacenService.SelectComprobantePorFolio(vm.folio!));
            if (comprobante == null)
            {
                vm.resultado = "noencontrado";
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

            return View("~/Views/Almacen/VerificarComprobante.cshtml", vm);
        }

        private ComprobanteAlmacenVM? ArmarComprobante(ComprobanteAlmacenVM? vm)
        {
            if (vm == null)
            {
                return null;
            }

            var e = vm.encabezado;
            vm.codigoVerificacion = firmaService.CodigoMovimientoAlmacen(
                e.IdLogsAlmacen, e.Folio, e.Fecha, e.Tipo, vm.lineas.SelectMany(l => l.Seriales));
            return vm;
        }

        public IActionResult GetDetallesProducto(int idProducto)
        {
            var data = (
                from a in context.Almacen
                where a.IdProducto == idProducto
                join e in context.Estatus on a.IdEstatus equals e.IdEstatus into est
                from e in est.DefaultIfEmpty()
                join al in context.Usuarios on a.IdAlmacenista equals al.IdUsuario into alm
                from al in alm.DefaultIfEmpty()
                join so in context.Usuarios on a.IdSolicitante equals so.IdUsuario into sol
                from so in sol.DefaultIfEmpty()
                orderby a.Fecha descending
                select new DetalleSerialAlmacenVM
                {
                    SerialNumber = a.SerialNumber,
                    Estatus = e != null ? e.NombreEstatus : null,
                    Movimiento = a.Movimiento,
                    Almacenista = al != null ? al.Nombre + " " + al.ApellidoPaterno : null,
                    Solicitante = so != null ? so.Nombre + " " + so.ApellidoPaterno : null,
                    RazonUso = a.RazonUso,
                    Fecha = a.Fecha
                }).ToList();

            return PartialView("DetallesProducto", data);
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