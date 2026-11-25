using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Ayudantes de comparación y rendimiento de los ficheros del vial (spec 020).</summary>
    static partial class Program
    {
        /// <summary>Lee el fichero, lo reescribe con <paramref name="rewrite"/> y exige los mismos bytes; si no, indica dónde empieza la diferencia.</summary>
        static void CheckRoundTripBytes(string path, Func<string, string> rewrite)
        {
            string original = RoadText.ReadAllText(path);
            string text = rewrite(path);
            if (text == original) return;
            int i = 0;
            while (i < text.Length && i < original.Length && text[i] == original[i]) i++;
            throw new Exception("Comprobación fallida: la ida y vuelta de " + Path.GetFileName(path) + " difiere en el byte " + i
                + ": esperado '" + (i < original.Length ? original.Substring(i, Math.Min(30, original.Length - i)) : "") + "' y salió '"
                + (i < text.Length ? text.Substring(i, Math.Min(30, text.Length - i)) : "") + "'");
        }

        /// <summary>T7.4 (RNF): cada lector lee el mayor de los ejemplos de su formato en menos de 1 s (incluido el arranque en frío).</summary>
        static void TestRoadPerformance()
        {
            RunRoadData(() =>
            {
                foreach (var c in new[]
                {
                    new Tuple<string, Action<string>>(".EJE", f => EjeFile.Read(f)),
                    new Tuple<string, Action<string>>(".LON", f => LonFile.Read(f)),
                    new Tuple<string, Action<string>>(".TRA", f => TraFile.Read(f)),
                    new Tuple<string, Action<string>>(".RAS", f => RasFile.Read(f)),
                    new Tuple<string, Action<string>>(".PER", f => PerFile.Read(f)),
                    new Tuple<string, Action<string>>(".SOB", f => SobFile.Read(f)),
                    new Tuple<string, Action<string>>(".PRJ", f => { try { PrjFile.Read(f); } catch (RoadFormatException) { } }),
                })
                {
                    string biggest = FilesWithExt(Examples25Dir, c.Item1, true).OrderByDescending(p => new FileInfo(p).Length).First();
                    var sw = Stopwatch.StartNew();
                    c.Item2(biggest);
                    sw.Stop();
                    Check(sw.ElapsedMilliseconds < 1000, "leer " + Path.GetFileName(biggest) + " (" + new FileInfo(biggest).Length + " bytes) tardó " + sw.ElapsedMilliseconds + " ms");
                }
            });
        }
    }
}
