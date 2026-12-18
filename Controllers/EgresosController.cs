using AgricolaDH_GApp.DataAccess;
using AgricolaDH_GApp.Models;
using AgricolaDH_GApp.Services;
using AgricolaDH_GApp.Services.Admin;
using AgricolaDH_GApp.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.Diagnostics;
using System.Security.Policy;

namespace AgricolaDH_GApp.Controllers
{
	public class EgresosController : Controller
	{
        private EgresosVM model = new EgresosVM();

        private readonly ILogger<EgresosController> _logger;
        private readonly AppDbContext context;
		private EgresoService egresoService;
		private ProductoService productoService;
		private UsuarioService usuarioService;
		private AlmacenService almacenService;
        private LogsEgresosService logsEgresosService;
		private ViewRenderService renderService;
        private BlobStorageService blobStorageService;


        public EgresosController(
			ILogger<EgresosController> logger, 
			AppDbContext _ctx, 
			EgresoService _egresoService,
			ViewRenderService _renderService,
            ProductoService _productoService,
			UsuarioService _usuarioService,
			AlmacenService _almacenService,
            LogsEgresosService _logsEgresosService,
            BlobStorageService __blobStorageService)
		{
			_logger = logger;
			context = _ctx;
			egresoService = _egresoService;
			productoService = _productoService;
			usuarioService = _usuarioService;
            almacenService = _almacenService;
            logsEgresosService = _logsEgresosService;
			renderService = _renderService;
            blobStorageService = __blobStorageService;

        }

        private void InicializarSesionUsuario(EgresosVM model)
        {
            int? idUsuario = HttpContext.Session.GetInt32("IdUsuario");
            int? idRol = HttpContext.Session.GetInt32("IdRol");

            model.productosList = productoService.SelectProductos();
            model.usuariosList = usuarioService.SelectUsuarios();
            model.ingenieroList = usuarioService.SelectUsuariosByIdRol(RolEnumerators.Ingeniero);

            // Solicitante: Administradores, Almacén y Egreso. Solo el Admin puede elegirlo;
            // cualquier otro usuario queda fijo como solicitante (se vuelve a forzar al guardar).
            model.solicitantesList = usuarioService.SelectUsuariosByIdRol(RolEnumerators.Administrador)
                .Concat(usuarioService.SelectUsuariosByIdRol(RolEnumerators.Almacen))
                .Concat(usuarioService.SelectUsuariosByIdRol(RolEnumerators.Egreso))
                .GroupBy(u => u.IdUsuario).Select(g => g.First())
                .OrderBy(u => u.NombreCompleto)
                .ToList();

            model.egreso.esAutorizado = idRol == RolEnumerators.Administrador;
            model.egreso.solicitanteFijo = idRol != RolEnumerators.Administrador;
            bool usuarioEsSolicitante = idUsuario != null && model.solicitantesList.Any(u => u.IdUsuario == idUsuario);
            model.egreso.IdSolicitante = usuarioEsSolicitante ? idUsuario!.Value : 0;
        }

        /// <summary>
        /// Valida el solicitante del lado del servidor. Devuelve null si es válido
        /// (y lo fija para usuarios de Almacén) o el mensaje de error.
        /// </summary>
        private string? ValidarSolicitante(EgresosVM model)
        {
            int? idUsuario = HttpContext.Session.GetInt32("IdUsuario");
            int? idRol = HttpContext.Session.GetInt32("IdRol");

            if (idRol != RolEnumerators.Administrador)
            {
                model.egreso.IdSolicitante = idUsuario ?? 0;
            }

            int idSolicitante = model.egreso.IdSolicitante;
            bool valido = idSolicitante > 0 && context.Usuarios.Any(u => u.IdUsuario == idSolicitante &&
                (u.IdRol == RolEnumerators.Administrador || u.IdRol == RolEnumerators.Almacen || u.IdRol == RolEnumerators.Egreso));
            return valido ? null : "El solicitante debe ser Administrador, Almacén o Egreso.";
        }

        [HttpGet]
		public IActionResult Index(DateTime? desde, DateTime? hasta)
		{
            // Por defecto, los últimos 7 días (por la fecha en que se hizo el egreso).
            model.Hasta = (hasta ?? DateTime.Today).Date;
            model.Desde = (desde ?? model.Hasta.AddDays(-7)).Date;
            if (model.Desde > model.Hasta)
            {
                (model.Desde, model.Hasta) = (model.Hasta, model.Desde);
            }

			model.folios = egresoService.SelectEgresosPorFolio(model.Desde, model.Hasta);
			return PartialView("~/Views/Egresos/Index.cshtml", model);
		}
		[HttpGet]
        public IActionResult EgresoForm()
        {
            InicializarSesionUsuario(model);
            return PartialView("~/Views/Egresos/EgresoForm.cshtml", model);
        }

        [HttpPost]
        public async Task<IActionResult> GenerarEgreso(EgresosVM model)
        {
            string? errorSolicitante = ValidarSolicitante(model);
            if (errorSolicitante != null)
            {
                return BadRequest(new { message = errorSolicitante });
            }

            // Solo la foto "Después" es obligatoria.
            if (model.egreso.FileDespues == null || model.egreso.FileDespues.Length == 0)
            {
                return BadRequest(new { message = "Falta la foto de evidencia \"Después\"." });
            }

            if (!egresoService.SerialesDisponiblesParaEgreso(model.almacenLista))
            {
                return BadRequest(new { message = "Uno o más productos ya no están disponibles para egreso (deben estar Fuera y en uso)." });
            }

            using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                Evidencia e = new Evidencia();
                context.Evidencia.Add(e);
                await context.SaveChangesAsync();

                DateTime hoy = DateTime.Today;
                DateTime mañana = hoy.AddDays(1);

                // obtener última secuencia del día (por rango)
                int ultimaSecuencia = await context.LogsEgresos
                    .Where(x => x.Fecha >= hoy && x.Fecha < mañana)
                    .MaxAsync(x => (int?)x.SecuenciaDia) ?? 0;

                int nuevaSecuencia = ultimaSecuencia + 1;

                // Insertar log

                LogsEgresos log = new LogsEgresos
                {
                    IdSolicitante = model.egreso.IdSolicitante,
                    Fecha = DateTime.Now,
                    SecuenciaDia = nuevaSecuencia,
                    Folio = $"{hoy:yyyyMMdd}-{nuevaSecuencia:D4}",
                    Comentarios = string.IsNullOrWhiteSpace(model.egreso.Comentarios) ? null : model.egreso.Comentarios.Trim()
                };
                int idLogsEgresos = logsEgresosService.InsertarLog(log);

                // Subir archivos a BlobStorage y esperar a que terminen: si una subida falla,
                // se lanza la excepción y la transacción se revierte (no queda egreso sin foto).
                model.egreso.IdEvidencia = e.IdEvidencia;
                model.egreso.PathAntes = model.egreso.FileAntes != null && model.egreso.FileAntes.Length > 0
                    ? await egresoService.UploadFileAsync(model, "Antes")
                    : null;
                model.egreso.PathDespues = await egresoService.UploadFileAsync(model, "Despues");

                egresoService.Generar(model, idLogsEgresos);

                await transaction.CommitAsync();
                return Ok(new { message = "Egreso generado correctamente."});
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Error al generar egreso");
                return BadRequest(new { message = "No se pudo generar el egreso (¿falló la subida de las fotos?). Intenta de nuevo." });
            }
        }

        [HttpPost]
        public IActionResult Detalles([FromBody] int IdEgreso)
        {
            model.egreso = egresoService.SelectEgreso(IdEgreso);
			model.egreso.Producto = productoService.SelectProducto(model.egreso.IdProducto).NombreProducto;
            model.egreso.Solicitante = context.Usuarios.Find(model.egreso.IdSolicitante).Username;
            model.egreso.PathAntes = context.Evidencia.Find(model.egreso.IdEvidencia).PathAntes;
            model.egreso.PathDespues = context.Evidencia.Find(model.egreso.IdEvidencia).PathDespues;
            if (model.egreso.IdLogsEgresos != null)
            {
                var log = context.LogsEgresos.Find(model.egreso.IdLogsEgresos.Value);
                model.egreso.Comentarios = log?.Comentarios;
                model.folio = log?.Folio;
            }
            return PartialView("~/Views/Egresos/Detalles.cshtml", model);
        }

        [HttpGet]
        public async Task<IActionResult> DescargarArchivo([FromQuery] string filename)
        {
            int res = 1;
            try
            {
				if (filename.IsNullOrEmpty())
					throw new Exception();
                var download = await blobStorageService.DownloadFileAsync(filename);
                return File(download.Content, download.ContentType ?? "application/octet-stream", filename);
            }
            catch
			{
                res = -1;
            }
            return Json(new { res });
        }

        [HttpPost]
        public IActionResult AgregarProductoLista(EgresosVM model)
        {
            InicializarSesionUsuario(model);

            if (model.almacen == null || string.IsNullOrWhiteSpace(model.almacen.SerialNumber))
                return PartialView("~/Views/Egresos/ListaProductos.cshtml", model);

            // Escáner: serial real. Admin tecleando: puede usar el texto impreso en la etiqueta.
            string capturado = SerialEtiqueta.Normalizar(model.almacen.SerialNumber);
            string? serial = SerialEtiqueta.Resolver(context, capturado, model.egreso.esAutorizado);

            if (serial == null)
            {
                model.avisoEscaneo = $"No se encontró la etiqueta {capturado}.";
            }
            else if (model.almacenLista.Exists(x => x.SerialNumber == serial))
            {
                model.avisoEscaneo = "Esa etiqueta ya está en la lista.";
            }
            else if (context.Egresos.Any(x => x.SerialNumber == serial))
            {
                model.avisoEscaneo = "Esa etiqueta ya se egresó.";
            }
            else
            {
                // Solo se egresa lo que salió de almacén: estatus Fuera y marcado "en uso".
                // Un serial que volvió a Almacén con una Entrada ya no califica.
                Almacen a = context.Almacen.First(x => x.SerialNumber == serial);
                if (a.IdEstatus != AlmacenService.EstatusFuera || !a.Uso)
                {
                    model.avisoEscaneo = "Esa etiqueta está en el almacén: primero hay que darle Salida.";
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

            model.almacen.SerialNumber = "";
            ModelState.Clear();
            return PartialView("~/Views/Egresos/ListaProductos.cshtml", model);
        }

        [HttpPost]
        public IActionResult EliminarProductoLista(EgresosVM model)
        {
            InicializarSesionUsuario(model);

            if (model.almacenLista.Count > 0)
                model.almacenLista.RemoveAt(model.almacenLista.Count - 1);
            return PartialView("~/Views/Egresos/ListaProductos.cshtml", model);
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