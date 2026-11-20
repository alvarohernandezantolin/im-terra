using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>.LON y .TRA de los ejemplos de el editor del programa de referencia y de los generados con el programa de referencia (spec 020: RF-3, RF-4, RF-10).</summary>
    static partial class Program
    {
        /// <summary>T4.5 (RF-3, RF-4, RF-10): los 12 .LON y los 12 .TRA de los ejemplos, y rendimiento con el mayor.</summary>
        static void TestRoadLonTraExamples()
        {
            RunRoadData(() =>
            {
                // .LON: 12 ficheros; 5 en formato REF 25 (idénticos byte a byte) y 7 de otras versiones (PK de 9 o 10 caracteres)
                string[] lons = FilesWithExt(Examples25Dir, ".LON", true);
                Check(lons.Length == 12, "se esperaban 12 .LON y hay " + lons.Length);
                int identical = 0, valuesOnly = 0;
                foreach (string f in lons)
                {
                    var d = LonFile.Read(f);
                    string rel = f.Substring(Examples25Dir.Length).TrimStart('\\');
                    Check(d.Issues.Count == 0 && d.RawLines.Count == 0 && d.Points.Count > 1, "avisos o datos inesperados en " + rel + ": " + string.Join("; ", d.Issues));
                    string text = LonFile.ToText(d);
                    if (text == RoadText.ReadAllText(f)) identical++;
                    else
                    {
                        var back = LonFile.Parse(text, rel);
                        Check(back.Points.Count == d.Points.Count && back.HeaderLines.SequenceEqual(d.HeaderLines)
                              && Enumerable.Range(0, d.Points.Count).All(i => d.Points[i].Pk == back.Points[i].Pk && d.Points[i].Elevation == back.Points[i].Elevation && d.Points[i].Comment == back.Points[i].Comment),
                            "los valores de " + rel + " cambian al reescribirlo");
                        valuesOnly++;
                    }
                }
                Check(identical == 5 && valuesOnly == 7, ".LON: " + identical + " idénticos y " + valuesOnly + " solo por valores (se esperaban 5 y 7)");

                // .TRA: 12 ficheros, todos en formato REF 25
                string[] tras = FilesWithExt(Examples25Dir, ".TRA", true);
                Check(tras.Length == 12, "se esperaban 12 .TRA y hay " + tras.Length);
                long lines = 0;
                foreach (string f in tras)
                {
                    var d = TraFile.Read(f);
                    string rel = f.Substring(Examples25Dir.Length).TrimStart('\\');
                    Check(d.Issues.Count == 0 && d.RawLines.Count == 0, "avisos inesperados en " + rel + ": " + string.Join("; ", d.Issues));
                    Check(d.Profiles.All(q => q.Points.Zip(q.Points.Skip(1), (a, b) => a.Offset <= b.Offset).All(ok => ok)), "desplazamientos no crecientes en " + rel);
                    lines += d.Profiles.Sum(q => q.Points.Count);
                    CheckTraRoundTrip(f);
                }
                Check(lines == 33590, "los 12 .TRA suman " + lines + " líneas de datos (se esperaban 33590)");

                // Rendimiento: el mayor de los ejemplos (~250 KB) se lee en menos de 1 s
                string biggest = tras.OrderByDescending(p => new FileInfo(p).Length).First();
                var sw = Stopwatch.StartNew();
                TraFile.Read(biggest);
                sw.Stop();
                Check(sw.ElapsedMilliseconds < 1000, "leer " + Path.GetFileName(biggest) + " tardó " + sw.ElapsedMilliseconds + " ms");
            });
            RunRoadPruebas(() =>
            {
                foreach (string f in FilesWithExt(Pruebas25Dir, ".LON", false)) { Check(LonFile.Read(f).Issues.Count == 0, "avisos en " + f); CheckLonRoundTrip(f); }
                foreach (string f in FilesWithExt(Pruebas25Dir, ".TRA", false)) { Check(TraFile.Read(f).Issues.Count == 0, "avisos en " + f); CheckTraRoundTrip(f); }
            });
        }
    }
}
