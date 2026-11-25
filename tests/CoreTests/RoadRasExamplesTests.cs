using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>.RAS de los ejemplos de el editor del programa de referencia y de los generados con el programa de referencia (spec 020: RF-5, RF-10).</summary>
    static partial class Program
    {
        /// <summary>Todos los ficheros con la extensión (sin distinguir mayúsculas) bajo una carpeta, ordenados.</summary>
        static string[] FilesWithExt(string dir, string ext, bool recursive)
        {
            return Directory.GetFiles(dir, "*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                .Where(p => string.Equals(Path.GetExtension(p), ext, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>T3.4 (RF-5, RF-10): los 12 .RAS de los ejemplos y los 4 generados con el programa de referencia.</summary>
        static void TestRoadRasExamples()
        {
            RunRoadData(() =>
            {
                string[] files = FilesWithExt(Examples25Dir, ".RAS", true);
                Check(files.Length == 12, "se esperaban 12 .RAS en los ejemplos y hay " + files.Length);
                int six = 0, two = 0, parabolic = 0;
                foreach (string f in files)
                {
                    var d = RasFile.Read(f);
                    string rel = f.Substring(Examples25Dir.Length).TrimStart('\\');
                    Check(d.Issues.Count == 0 && d.RawLines.Count == 0, "avisos inesperados en " + rel + ": " + string.Join("; ", d.Issues));
                    Check(d.Vertices.Count >= 2, "pocos vértices en " + rel);
                    Check(d.Vertices.All(v => v.Kind == "P" || v.Kind == ""), "solo letra P en los ejemplos de el editor del programa de referencia: " + rel);
                    if (d.Layout == RasLayout.TwoColumns) two++; else six++;
                    parabolic += d.Vertices.Count(v => v.Parameter != 0);
                    CheckRasRoundTrip(f);   // todos están en formato REF 25 (encuesta T1.3): idénticos byte a byte
                }
                Check(six == 10 && two == 2, "variantes: " + six + " de seis columnas y " + two + " de dos");
                Check(parabolic > 0, "debe haber acuerdos parabólicos en los ejemplos");
            });
            RunRoadPruebas(() =>
            {
                string[] files = FilesWithExt(Pruebas25Dir, ".RAS", false);
                Check(files.Length >= 4, "se esperaban al menos 4 .RAS generados con el programa de referencia y hay " + files.Length);
                foreach (string f in files)
                {
                    var d = RasFile.Read(f);
                    Check(d.Issues.Count == 0, "avisos inesperados en " + Path.GetFileName(f) + ": " + string.Join("; ", d.Issues));
                    CheckRasRoundTrip(f);
                }
                // Eje1.RAS (Copiar Terreno a Rasante): un vértice por punto del perfil, sin acuerdos
                var e = RasFile.Read(Pruebas25("Eje1.RAS"));
                Check(e.Vertices.Count == 36 && e.Vertices.All(v => v.Parameter == 0 && v.Kind == "P"), "Eje1.RAS");
            });
        }
    }
}
