using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CoreTests
{
    /// <summary>
    /// Pruebas de los ficheros del vial de tcpMDT (lectura y escritura): ayudantes comunes y comprobación de datos.
    /// Los ficheros de tcpMDT NO están en el repositorio (principio 7): se leen de carpetas externas.
    ///   ITCP_EJEMPLOS25   ejemplos de Aplitop (por defecto C:\MDT25_Ejemplos).
    ///   ITCP_PRUEBAS25    ficheros generados con tcpMDT 25 para las pruebas (sin valor por defecto: depende del equipo).
    ///   ITCP_SIN_EJEMPLOS25  si existe, se omiten las pruebas que necesitan esos datos.
    /// </summary>
    static partial class Program
    {
        const string DefaultExamples25 = @"C:\MDT25_Ejemplos";

        static bool Skip25 => Environment.GetEnvironmentVariable("ITCP_SIN_EJEMPLOS25") != null;

        static string Examples25Dir => Environment.GetEnvironmentVariable("ITCP_EJEMPLOS25") ?? DefaultExamples25;

        /// <summary>Carpeta de los ficheros generados con tcpMDT 25; null si no se ha definido ITCP_PRUEBAS25.</summary>
        static string Pruebas25Dir => Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");

        /// <summary>Ruta de un fichero de los ejemplos de tcpMDT 25.</summary>
        static string Ex25(string rel) => Path.Combine(Examples25Dir, rel);

        /// <summary>Ruta de un fichero generado con tcpMDT 25 (exige que ITCP_PRUEBAS25 esté definida).</summary>
        static string Pruebas25(string rel)
        {
            string dir = Pruebas25Dir;
            if (dir == null) throw new InvalidOperationException("La variable de entorno ITCP_PRUEBAS25 no está definida.");
            return Path.Combine(dir, rel);
        }

        /// <summary>Como <c>Run</c>, pero omite la prueba (con aviso explícito) si no se pueden usar los datos de tcpMDT 25.</summary>
        static void RunRoad(string name, Action a, bool needsPruebas = false)
        {
            if (Skip25) { Console.WriteLine("[OMITIDA] {0} (ITCP_SIN_EJEMPLOS25)", name); return; }
            if (needsPruebas && Pruebas25Dir == null) { Console.WriteLine("[OMITIDA] {0} (ITCP_PRUEBAS25 no definida)", name); return; }
            Run(name, a);
        }

        static void TestRoadDataPresent()
        {
            var missing = new List<string>();
            if (!Directory.Exists(Examples25Dir)) missing.Add(Examples25Dir);
            else
                foreach (string sub in new[] { "Ejemplo03", "Ejemplo08", "Ejemplo11", "Ejemplo13" })
                    if (!Directory.Exists(Ex25(sub))) missing.Add(Ex25(sub));
            string pr = Pruebas25Dir;
            if (pr != null && !Directory.Exists(pr)) missing.Add(pr);
            Check(missing.Count == 0, "faltan datos de tcpMDT 25: " + string.Join("; ", missing)
                + ". Defina ITCP_EJEMPLOS25 / ITCP_PRUEBAS25 o ITCP_SIN_EJEMPLOS25=1 para omitir estas pruebas.");
        }
    }
}
