using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>
    /// Pruebas de los ficheros del vial de el programa de referencia (lectura y escritura): ayudantes comunes y comprobación de datos.
    /// Los ficheros de el programa de referencia NO están en el repositorio (principio 7): se leen de carpetas externas.
    ///   ITCP_EJEMPLOS25   ejemplos de el editor del programa de referencia (por defecto C:\REF25_Ejemplos).
    ///   ITCP_PRUEBAS25    ficheros generados con el programa de referencia para las pruebas (sin valor por defecto: depende del equipo).
    ///   ITCP_SIN_EJEMPLOS25  si existe, se omiten las pruebas que necesitan esos datos.
    /// </summary>
    static partial class Program
    {
        const string DefaultExamples25 = @"C:\REF25_Ejemplos";

        static bool Skip25 => Environment.GetEnvironmentVariable("ITCP_SIN_EJEMPLOS25") != null;

        static string Examples25Dir => Environment.GetEnvironmentVariable("ITCP_EJEMPLOS25") ?? DefaultExamples25;

        /// <summary>Carpeta de los ficheros generados con el programa de referencia; null si no se ha definido ITCP_PRUEBAS25.</summary>
        static string Pruebas25Dir => Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");

        /// <summary>Ruta de un fichero de los ejemplos de el programa de referencia.</summary>
        static string Ex25(string rel) => Path.Combine(Examples25Dir, rel);

        /// <summary>Ruta de un fichero generado con el programa de referencia (exige que ITCP_PRUEBAS25 esté definida).</summary>
        static string Pruebas25(string rel)
        {
            string dir = Pruebas25Dir;
            if (dir == null) throw new InvalidOperationException("La variable de entorno ITCP_PRUEBAS25 no está definida.");
            return Path.Combine(dir, rel);
        }

        /// <summary>Como <c>Run</c>, pero omite la prueba (con aviso explícito) si no se pueden usar los datos de el programa de referencia.</summary>
        static void RunRoad(string name, Action a, bool needsPruebas = false)
        {
            if (Skipped(name)) return;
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
            Check(missing.Count == 0, "faltan datos de el programa de referencia: " + string.Join("; ", missing)
                + ". Defina ITCP_EJEMPLOS25 / ITCP_PRUEBAS25 o ITCP_SIN_EJEMPLOS25=1 para omitir estas pruebas.");
        }

        /// <summary>T2.1 (spec 020, RF-9/RF-10, D-2/D-3): formato de ancho fijo estilo printf, con el signo del cero y sin depender de la cultura.</summary>
        static void TestRoadFormatFixed()
        {
            var old = Thread.CurrentThread.CurrentCulture;
            try
            {
                foreach (string culture in new[] { "es-ES", "en-US", "" })
                {
                    Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
                    var cases = new object[][]
                    {
                        new object[] { 0.0, 8, 3, "   0.000" },
                        new object[] { -0.0, 8, 3, "  -0.000" },          // cero negativo (aparece en .TRA, .EJE y .PER reales)
                        new object[] { -0.0004, 8, 3, "  -0.000" },       // se redondea a cero pero conserva el signo, como printf
                        new object[] { 0.0004, 8, 3, "   0.000" },
                        new object[] { 1234.5, 9, 3, " 1234.500" },
                        new object[] { -10.885, 6, 3, "-10.885" },        // el ancho no trunca
                        new object[] { -10.885, 8, 3, " -10.885" },
                        new object[] { 2.0005, 8, 3, "   2.001" },        // en binario es 2.0005000000000001669...
                        new object[] { 2.675, 8, 2, "    2.67" },         // en binario es 2.67499999...: .NET Framework daría 2.68, printf y .NET 8 dan 2.67
                        new object[] { 0.0005, 8, 3, "   0.001" },        // en binario es 0.00050000...01
                        new object[] { 0.125, 6, 2, "  0.13" },           // empate exacto: se redondea hacia fuera (decisión documentada)
                        new object[] { 999.9996, 9, 3, " 1000.000" },     // acarreo que añade una cifra
                        new object[] { -999.9996, 10, 3, " -1000.000" },
                        new object[] { 1e-5, 8, 3, "   0.000" },
                        new object[] { 7.0, 8, 3, "   7.000" },
                        new object[] { 123456789.123456, 16, 6, "123456789.123456" },
                        new object[] { 418405.35411229, 15, 8, "418405.35411229" },
                        new object[] { 4167131.36703795, 21, 8, "     4167131.36703795" },
                        new object[] { -94.99999968, 16, 8, "    -94.99999968" },
                        new object[] { 1234.047, 12, 6, " 1234.047000" },
                        new object[] { 1e21, 3, 1, "1000000000000000000000.0" },
                    };
                    foreach (var c in cases)
                    {
                        string got = RoadText.FormatFixed((double)c[0], (int)c[1], (int)c[2]);
                        Check(got == (string)c[3], string.Format("FormatFixed({0}, {1}, {2}) con cultura '{3}': esperado '{4}' y salió '{5}'",
                            ((double)c[0]).ToString("R", CultureInfo.InvariantCulture), c[1], c[2], culture, c[3], got));
                    }
                }
                foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
                {
                    bool failed = false;
                    try { RoadText.FormatFixed(bad, 8, 3); } catch (ArgumentOutOfRangeException) { failed = true; }
                    Check(failed, "FormatFixed debe rechazar " + bad);
                }
            }
            finally { Thread.CurrentThread.CurrentCulture = old; }
        }
    }
}
