using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Spec 021, RF-15: comparar los puntos con la superficie.</summary>
        static void TestSurfaceCompare()
        {
            // plano_prueba: Z = 100 + 0,1·X + 0,05·Y sobre el cuadrado (0,0)-(100,100) (la superficie de el programa de referencia)
            SurfaceZ plane = delegate (double x, double y, out double zz)
            {
                zz = 100 + 0.1 * x + 0.05 * y;
                return x >= 0 && x <= 100 && y >= 0 && y <= 100;
            };
            var pts = ReadPointDump(P021("p17a_antes_cota.txt"));
            Check(pts.Count == 47, "47 puntos");
            var res = SurfaceCompare.Compare(pts, plane);
            Check(res.Rows.Count == 47 && res.Compared == 46 && res.Outside == 1, "46 comparados y 1 fuera");
            Check(Names(res.Rows.Select(r => new EditPoint { Name = r.Name })) == string.Join(",", Enumerable.Range(1, 47)), "orden de numeración");

            // La tabla de la ventana «Diferencia de Cotas» de el programa de referencia (§25.12), puntos 37 a 47
            var esperado = new Dictionary<string, string[]> {
                { "37", new[] { "70.000", "40.000", "107.500", "109.000", "-1.500" } },
                { "38", new[] { "10.000", "40.000", "104.500", "103.000", "1.500" } },
                { "39", new[] { "40.000", "70.000", "106.000", "107.500", "-1.500" } },
                { "40", new[] { "50.000", "50.000", "106.707", "107.500", "-0.793" } },
                { "41", new[] { "45.000", "45.000", "106.354", "106.750", "-0.396" } },
                { "42", new[] { "25.000", "35.000", "105.293", "104.250", "1.043" } },
                { "43", new[] { "55.000", "75.000", "107.768", "109.250", "-1.482" } },
                { "44", new[] { "31.000", "31.000", "105.364", "104.650", "0.714" } },
                { "45", new[] { "47.000", "47.000", "105.505", "107.050", "-1.545" } },
                { "46", new[] { "33.000", "33.000", "106.495", "104.950", "1.545" } },
                { "47", new[] { "150.000", "50.000", "111.523", "--", "--" } } };
            var table = res.ToTable();
            Check(table.Count == 47 && CompareResult.Header.Length == 6 && CompareResult.Header[5] == "Z - CS" && CompareResult.Header[4] == "Cota Sup.", "tabla y cabecera");
            foreach (var kv in esperado)
            {
                var row = table.First(t => t[0] == kv.Key);
                Check(row.Skip(1).SequenceEqual(kv.Value), "fila " + kv.Key + ": " + string.Join(" | ", row) + " y se esperaba " + string.Join(" | ", kv.Value));
            }
            var first = table[0];
            Check(first[0] == "1" && first[1] == "0.000" && first[4] == "100.000" && first[5] == "0.000", "los puntos de la rejilla coinciden con el plano (diferencia 0,000)");
            var neg0 = SurfaceCompare.Compare(new[] { EP("1", 0, 0, 100 - 0.0004) }, plane).ToTable()[0];
            Check(neg0[5] == "-0.000" || neg0[5] == "0.000", "redondeo de una diferencia mínima");

            // Resumen propio
            var diffs = res.Rows.Where(r => r.Diff.HasValue).Select(r => r.Diff.Value).ToList();
            Check(Math.Abs(res.Max - diffs.Max()) < 1e-12 && Math.Abs(res.Min - diffs.Min()) < 1e-12 && Math.Abs(res.Mean - diffs.Average()) < 1e-12 && Math.Abs(res.Max - 1.545) < 1e-3 && Math.Abs(res.Min + 1.545) < 1e-3, "máximo, mínimo y media");
            Check(res.Summary.StartsWith("47 puntos: 46 comparados, 1 fuera de la superficie; diferencia máxima 1.545, mínima -1.545"), "texto del resumen: " + res.Summary);
            Check(res.Rows.First(r => r.Name == "47").Diff == null && res.Rows.First(r => r.Name == "47").SurfaceZ == null, "el punto fuera no tiene diferencia");

            // Sin superficie
            var none = SurfaceCompare.Compare(pts, null);
            Check(none.Rows.Count == 0 && none.Warnings.Count == 1 && none.Warnings[0] == "No hay superficie.", "sin superficie: «No hay superficie.»");
            // Puntos sin cota dentro de la superficie: cota de la superficie sin diferencia
            var noz = SurfaceCompare.Compare(new[] { EP("1", 10, 10, double.NaN), EP("2", 10, 10, 102) }, plane);
            Check(noz.Compared == 1 && noz.Outside == 1 && noz.Rows[0].SurfaceZ.HasValue && !noz.Rows[0].Diff.HasValue, "punto sin cota: lleva la de la superficie y «--» en la diferencia");
            Check(noz.ToTable()[0][3] == "--" && noz.ToTable()[0][4] == "101.500" && noz.ToTable()[0][5] == "--", "tabla con «--»");
            // Todos fuera y sin puntos
            var out1 = SurfaceCompare.Compare(new[] { EP("1", 500, 500, 1) }, plane);
            Check(out1.Compared == 0 && out1.Max == 0 && out1.Summary == "1 puntos, ninguno dentro de la superficie.", "todos fuera");
            Check(SurfaceCompare.Compare(new EditPoint[0], plane).Rows.Count == 0, "sin puntos");
            // La entrada no se modifica y el orden es el natural
            var un = SurfaceCompare.Compare(new[] { EP("10", 1, 1, 1), EP("2", 1, 1, 1), EP("A", 1, 1, 1) }, plane);
            Check(string.Join(",", un.Rows.Select(r => r.Name)) == "2,10,A", "orden natural");
        }
    }
}
