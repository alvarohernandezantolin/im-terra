using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IMTerra.Cad
{
    /// <summary>
    /// Datos de las sondas que comparan con referencia (carpetas de <c>ITCP_PRUEBAS25</c>). No están en el repositorio porque salen del programa de referencia y de sus ejemplos: si
    /// faltan, la sonda se omite con una línea «OMITIDO» en su informe en vez de dar fallos en cadena.
    /// </summary>
    internal static class ProbeData
    {
        /// <summary>Carpeta de ejemplos (variable <c>ITCP_EJEMPLOS</c>); si no está definida, un texto que lo dice y que no existe como carpeta.</summary>
        public static string Examples
        {
            get
            {
                string ex = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
                return string.IsNullOrWhiteSpace(ex) ? "(sin ITCP_EJEMPLOS)" : ex;
            }
        }

        /// <summary>True (y escribe «OMITIDO…» en el informe y en la línea de órdenes) si no está la carpeta o falta alguno de los ficheros.</summary>
        public static bool Omit(string command, Action<string> line, string folder, params string[] files)
        {
            string reason = Missing(folder, files);
            if (reason == null) return false;
            line("OMITIDO " + reason);
            CadUtil.Msg(command + ": omitida. " + reason);
            return true;
        }

        /// <summary>Lo que falta, o null si está todo.</summary>
        static string Missing(string folder, IEnumerable<string> files)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25"))) return "No está definida la variable ITCP_PRUEBAS25 (carpeta con los datos de referencia).";
            string name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (!Directory.Exists(folder)) return "No está la carpeta ITCP_PRUEBAS25\\" + name + ".";
            var lost = files.Where(f => !File.Exists(Path.Combine(folder, f))).Distinct().ToList();
            return lost.Count == 0 ? null : "Faltan ficheros en ITCP_PRUEBAS25\\" + name + ": " + string.Join(", ", lost) + ".";
        }
    }
}
