using AgricolaDH_GApp.DataAccess;

namespace AgricolaDH_GApp.Services
{
    /// <summary>
    /// Las etiquetas impresas llevan el serial real en el código de barras y el serial
    /// "revuelto" (mitades invertidas) como texto. Así, quien no es Admin solo puede
    /// capturar escaneando; el Admin puede teclear el texto de la etiqueta.
    /// </summary>
    public static class SerialEtiqueta
    {
        public static string Normalizar(string? s) => (s ?? "").Trim().ToUpperInvariant();

        /// <summary>Igual que ScrambleSerial de las vistas: mitad derecha + mitad izquierda.</summary>
        public static string Revolver(string? s)
        {
            s = Normalizar(s);
            if (s.Length < 2) return s;
            int mid = s.Length / 2;
            return s.Substring(mid) + s.Substring(0, mid);
        }

        /// <summary>Inverso de <see cref="Revolver"/> (también para longitudes impares).</summary>
        public static string Desrevolver(string? s)
        {
            s = Normalizar(s);
            if (s.Length < 2) return s;
            int corte = s.Length - s.Length / 2;
            return s.Substring(corte) + s.Substring(0, corte);
        }

        /// <summary>
        /// Devuelve el serial real que existe en Almacén para lo capturado, o null.
        /// Primero busca tal cual (escáner o serial real); si se permite texto (Admin),
        /// prueba también el serial impreso en la etiqueta.
        /// </summary>
        public static string? Resolver(AppDbContext context, string? capturado, bool permitirTextoEtiqueta)
        {
            string serial = Normalizar(capturado);
            if (serial == "") return null;

            if (context.Almacen.Any(a => a.SerialNumber == serial)) return serial;

            if (permitirTextoEtiqueta)
            {
                string real = Desrevolver(serial);
                if (real != serial && context.Almacen.Any(a => a.SerialNumber == real)) return real;
            }
            return null;
        }
    }
}
