using Microsoft.AspNetCore.Authentication;

namespace AgricolaDH_GApp.Helper
{
    /// <summary>
    /// Exige una sesión válida en todo el sistema (salvo login y recuperación de contraseña).
    /// Una sesión es válida si el login (cookie) sigue vigente Y la sesión del servidor
    /// conserva IdUsuario/IdRol. Si el login sigue pero la sesión se perdió (30 min sin
    /// actividad, reinicio o publicación del servidor), se cierra la sesión: así nadie queda
    /// "dentro" sin que el sistema sepa quién es ni qué rol tiene.
    /// Las pantallas se cargan por AJAX dentro del layout: para esas peticiones se responde
    /// 401 y el layout manda al login completo, en lugar de pintar el login dentro de la página.
    /// </summary>
    public class SesionActivaMiddleware
    {
        private static readonly string[] RutasPublicas =
        {
            "/Login",       // login, logout y recuperación de contraseña
            "/Home/Error",
        };

        private readonly RequestDelegate next;

        public SesionActivaMiddleware(RequestDelegate next)
        {
            this.next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (EsPublica(context.Request.Path))
            {
                await next(context);
                return;
            }

            await context.Session.LoadAsync();
            bool autenticado = context.User.Identity?.IsAuthenticated == true;
            bool sesionViva = context.Session.GetInt32("IdUsuario") != null;

            if (autenticado && sesionViva)
            {
                await next(context);
                return;
            }

            if (autenticado)
            {
                await context.SignOutAsync("CookieAuth");
            }
            context.Session.Clear();

            if (EsPeticionDePagina(context.Request))
            {
                // "expirada" solo si sí había una sesión que se cerró (no a quien apenas llega).
                string destino = "/Login/Index" + (autenticado ? "?expirada=true" : "?");
                if (HttpMethods.IsGet(context.Request.Method))
                {
                    string returnUrl = context.Request.PathBase + context.Request.Path + context.Request.QueryString;
                    if (returnUrl != "/" && !returnUrl.StartsWith("/Home", StringComparison.OrdinalIgnoreCase))
                    {
                        destino += "&ReturnUrl=" + Uri.EscapeDataString(returnUrl);
                    }
                }
                destino = destino.Replace("?&", "?").TrimEnd('?');
                context.Response.Redirect(destino);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers["X-Sesion-Expirada"] = "1";
        }

        private static bool EsPublica(PathString path) =>
            RutasPublicas.Any(r => path.StartsWithSegments(r, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Navegación normal del navegador (pide HTML y no es AJAX). Las llamadas de jQuery
        /// mandan X-Requested-With; las de fetch no piden text/html.
        /// </summary>
        private static bool EsPeticionDePagina(HttpRequest request)
        {
            if (request.Headers["X-Requested-With"] == "XMLHttpRequest") return false;
            string accept = request.Headers.Accept.ToString();
            return accept.Contains("text/html", StringComparison.OrdinalIgnoreCase);
        }
    }
}
