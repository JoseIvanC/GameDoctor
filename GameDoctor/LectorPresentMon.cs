using System.Globalization;
using System.IO;
using System.Text;

namespace GameDoctor
{
    internal readonly record struct FotogramaPresentMon(
        string Aplicacion, int? IdProceso, string Cadena, double Milisegundos)
    {
        public bool CoincideCon(int pid, string ejecutable) =>
            IdProceso is int id
                ? id == pid
                : Aplicacion.Equals(ejecutable, StringComparison.OrdinalIgnoreCase);
    }

    internal sealed class LectorPresentMon
    {
        private int aplicacion = -1;
        private int proceso = -1;
        private int cadena = -1;
        private int tiempo = -1;

        public bool TieneEncabezado => aplicacion >= 0 && tiempo >= 0;

        public FotogramaPresentMon? LeerLinea(string? linea)
        {
            if (string.IsNullOrWhiteSpace(linea))
                return null;

            string[] datos = SepararColumnas(linea.TrimStart('\uFEFF'));
            if (!TieneEncabezado || (aplicacion < datos.Length &&
                EsColumna(datos[aplicacion], "Application")))
            {
                aplicacion = Array.FindIndex(datos, x => EsColumna(x, "Application"));
                proceso = Array.FindIndex(datos, x => EsColumna(x, "ProcessID"));
                cadena = Array.FindIndex(datos, x => EsColumna(x, "SwapChainAddress"));
                tiempo = Array.FindIndex(datos, x => EsColumna(x, "MsBetweenPresents"));

                if (tiempo < 0)
                    tiempo = Array.FindIndex(datos, x => EsColumna(x, "FrameTime"));

                return null;
            }

            if (datos.Length <= Math.Max(aplicacion, tiempo) ||
                !double.TryParse(datos[tiempo], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double ms) ||
                !double.IsFinite(ms) || ms <= 0)
            {
                return null;
            }

            string ejecutable = NormalizarEjecutable(datos[aplicacion]);
            if (ejecutable.Length == 0)
                return null;

            int? pid = proceso >= 0 && proceso < datos.Length &&
                int.TryParse(datos[proceso], NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out int id) && id > 0
                ? id
                : null;

            string direccion = cadena >= 0 && cadena < datos.Length
                ? datos[cadena].Trim()
                : "";

            return new FotogramaPresentMon(ejecutable, pid, direccion, ms);
        }

        public static string NormalizarEjecutable(string texto)
        {
            string nombre = Path.GetFileName(texto.Trim().Trim('"')).Trim();
            if (nombre.Length == 0 || nombre.StartsWith('<'))
                return nombre;

            return nombre.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? nombre
                : nombre + ".exe";
        }

        private static bool EsColumna(string valor, string encabezado) =>
            valor.Trim().Equals(encabezado, StringComparison.OrdinalIgnoreCase);

        private static string[] SepararColumnas(string linea)
        {
            if (!linea.Contains('"'))
                return linea.Split(',');

            var columnas = new List<string>();
            var campo = new StringBuilder();
            bool entreComillas = false;

            for (int i = 0; i < linea.Length; i++)
            {
                char caracter = linea[i];
                if (caracter == '"')
                {
                    if (entreComillas && i + 1 < linea.Length && linea[i + 1] == '"')
                    {
                        campo.Append('"');
                        i++;
                    }
                    else
                    {
                        entreComillas = !entreComillas;
                    }
                }
                else if (caracter == ',' && !entreComillas)
                {
                    columnas.Add(campo.ToString());
                    campo.Clear();
                }
                else
                {
                    campo.Append(caracter);
                }
            }

            columnas.Add(campo.ToString());
            return columnas.ToArray();
        }
    }

    internal sealed class ResumenFotogramas
    {
        public int Cantidad { get; private set; }
        public double TotalMs { get; private set; }
        public double MaximoMs { get; private set; }
        public int Picos { get; private set; }
        public double Fps => 1000.0 * Cantidad / TotalMs;

        public void Agregar(double ms)
        {
            Cantidad++;
            TotalMs += ms;
            MaximoMs = Math.Max(MaximoMs, ms);

            if (ms >= 20)
                Picos++;
        }
    }
}

