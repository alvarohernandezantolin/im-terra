using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Recorrido global de los ficheros del vial (spec 020: RF-1 a RF-8 y RF-10).</summary>
    static partial class Program
    {
        /// <summary>
        /// T7.1: los 70 ficheros de el editor del programa de referencia (16 .EJE, 12 .LON, 12 .TRA, 12 .RAS, 5 .PER, 3 .SOB y 10 .PRJ) y los generados con el programa de referencia se
        /// leen; los de los cuatro formatos que se escriben se reescriben y se comparan (lista «byte a byte» de la encuesta T1.3).
        /// </summary>
        static void TestRoadAllFilesRoundTrip()
        {
            RunRoadData(() =>
            {
                int total = 0;
                foreach (var kv in new[] { new[] { ".EJE", "16" }, new[] { ".LON", "12" }, new[] { ".TRA", "12" }, new[] { ".RAS", "12" }, new[] { ".PER", "5" }, new[] { ".SOB", "3" }, new[] { ".PRJ", "10" } })
                {
                    int n = FilesWithExt(Examples25Dir, kv[0], true).Length;
                    Check(n == int.Parse(kv[1]), "se esperaban " + kv[1] + " ficheros " + kv[0] + " y hay " + n);
                    total += n;
                }
                Check(total == 70, "total de ficheros de ejemplo: " + total);

                int identical = 0, valuesOnly = 0;
                foreach (string f in FilesWithExt(Examples25Dir, ".EJE", true)) { CheckEjeRoundTrip(f); identical++; }
                foreach (string f in FilesWithExt(Examples25Dir, ".TRA", true)) { CheckTraRoundTrip(f); identical++; }
                foreach (string f in FilesWithExt(Examples25Dir, ".RAS", true)) { CheckRasRoundTrip(f); identical++; }
                foreach (string f in FilesWithExt(Examples25Dir, ".LON", true))
                {
                    if (LonFile.ToText(LonFile.Read(f)) == RoadText.ReadAllText(f)) identical++; else valuesOnly++;
                }
                Check(identical == 45 && valuesOnly == 7, "ejemplos: " + identical + " idénticos byte a byte y " + valuesOnly + " solo por valores (se esperaban 45 y 7)");
                foreach (string f in FilesWithExt(Examples25Dir, ".PER", true)) PerFile.Read(f);
                foreach (string f in FilesWithExt(Examples25Dir, ".SOB", true)) SobFile.Read(f);
            });
            RunRoadPruebas(() =>
            {
                int identical = 0;
                foreach (string f in FilesWithExt(Pruebas25Dir, ".EJE", false)) { CheckEjeRoundTrip(f); identical++; }
                foreach (string f in FilesWithExt(Pruebas25Dir, ".LON", false)) { CheckLonRoundTrip(f); identical++; }
                foreach (string f in FilesWithExt(Pruebas25Dir, ".TRA", false)) { CheckTraRoundTrip(f); identical++; }
                foreach (string f in FilesWithExt(Pruebas25Dir, ".RAS", false)) { CheckRasRoundTrip(f); identical++; }
                Check(identical >= 8, "generados con el programa de referencia: " + identical + " idénticos byte a byte (se esperaban al menos 8)");
                foreach (string f in FilesWithExt(Pruebas25Dir, ".PER", false)) PerFile.Read(f);
                foreach (string f in FilesWithExt(Pruebas25Dir, ".SOB", false)) SobFile.Read(f);
            });
        }
    }
}
