using AgricolaDH_GApp.Models;
using System.Security.Cryptography;
using System.Text;

namespace AgricolaDH_GApp.Services
{
    /// <summary>
    /// Firma los comprobantes para que se puedan verificar contra el sistema.
    /// El código es un HMAC-SHA256 (con una llave que solo tiene el servidor) sobre los datos
    /// del movimiento; sin la llave no se puede generar un código válido para datos alterados.
    /// La llave se configura en "Comprobantes:LlaveFirma" (user-secrets en local, App Settings
    /// en Azure: Comprobantes__LlaveFirma). Si cambia la llave, los comprobantes ya impresos
    /// dejan de verificar.
    /// </summary>
    public class ComprobanteFirmaService
    {
        private const string Crockford = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        private readonly byte[]? llave;

        public ComprobanteFirmaService(IConfiguration configuration, ILogger<ComprobanteFirmaService> logger)
        {
            string? valor = configuration["Comprobantes:LlaveFirma"];
            if (string.IsNullOrWhiteSpace(valor) || valor.Length < 32)
            {
                logger.LogError("Comprobantes:LlaveFirma no está configurada (mínimo 32 caracteres); los comprobantes se imprimirán sin código de verificación.");
                llave = null;
            }
            else
            {
                llave = Encoding.UTF8.GetBytes(valor);
            }
        }

        public bool Disponible => llave != null;

        /// <summary>Código de verificación de un ingreso, formato XXXX-XXXX. Null si no hay llave.</summary>
        public string? CodigoIngreso(Ingreso ingreso, IEnumerable<IngresoDetalle> detalle)
        {
            if (llave == null) return null;

            // Datos firmados: id, orden, fecha y cantidades por línea (orden estable).
            var lineas = detalle
                .GroupBy(d => d.IdProductoOrdenar)
                .OrderBy(g => g.Key)
                .Select(g => $"{g.Key}:{g.Sum(d => d.CantidadRecibida)}");
            string datos = $"ING|{ingreso.IdIngreso}|{ingreso.IdOrdenDeCompra}|{ingreso.Fecha:yyyyMMddHHmmss}|{string.Join(";", lineas)}";

            using var hmac = new HMACSHA256(llave);
            byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(datos));
            string codigo = Base32(hash, 8);
            return codigo.Substring(0, 4) + "-" + codigo.Substring(4, 4);
        }

        /// <summary>
        /// Código de verificación de un movimiento de almacén (folio de LogsAlmacen), formato
        /// XXXX-XXXX. Firma id, folio, fecha, tipo y las etiquetas del movimiento; si alguien
        /// cambia cantidades o seriales en el papel, el código deja de coincidir. Null si no hay llave.
        /// </summary>
        public string? CodigoMovimientoAlmacen(int idLogsAlmacen, string? folio, DateTime fecha, string tipo, IEnumerable<string> seriales)
        {
            if (llave == null) return null;

            var etiquetas = seriales
                .Select(s => (s ?? "").Trim().ToUpperInvariant())
                .Where(s => s != "")
                .OrderBy(s => s, StringComparer.Ordinal);
            string datos = $"ALM|{idLogsAlmacen}|{folio}|{fecha:yyyyMMddHHmmss}|{tipo}|{string.Join(";", etiquetas)}";

            using var hmac = new HMACSHA256(llave);
            byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(datos));
            string codigo = Base32(hash, 8);
            return codigo.Substring(0, 4) + "-" + codigo.Substring(4, 4);
        }

        /// <summary>Compara un código capturado/escaneado contra el esperado (tiempo constante).</summary>
        public static bool CodigoCoincide(string? esperado, string? recibido)
        {
            if (esperado == null || recibido == null) return false;
            string a = Normalizar(esperado);
            string b = Normalizar(recibido);
            return a.Length == b.Length &&
                   CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));
        }

        // Mayúsculas, sin guiones/espacios, y letras confundibles de Crockford (O→0, I/L→1).
        private static string Normalizar(string codigo) =>
            new string(codigo.ToUpperInvariant()
                .Where(c => c != '-' && !char.IsWhiteSpace(c))
                .Select(c => c == 'O' ? '0' : (c == 'I' || c == 'L') ? '1' : c)
                .ToArray());

        private static string Base32(byte[] bytes, int largo)
        {
            var sb = new StringBuilder();
            int buffer = 0, bits = 0;
            foreach (byte b in bytes)
            {
                buffer = (buffer << 8) | b;
                bits += 8;
                while (bits >= 5 && sb.Length < largo)
                {
                    sb.Append(Crockford[(buffer >> (bits - 5)) & 31]);
                    bits -= 5;
                }
                if (sb.Length >= largo) break;
            }
            return sb.ToString();
        }
    }
}
