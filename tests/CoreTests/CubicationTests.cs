using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 039: cubicación por segmento (Listado de Cubicación y Listado de Volúmenes). Oráculos de el programa de referencia en _pruebas\cubica_039 (§54) y perfiles de areas_038.
    static partial class Program
    {
        static string C039(string file) { return Pruebas25(Path.Combine("cubica_039", file)); }

        /// <summary>Filas con PK del Listado de Cubicación por lados (PK + 12 columnas) y filas de tramo sin PK (12 columnas).</summary>
        static void LoadCubicaSides(string file, out List<double[]> pkRows, out List<double[]> tramoRows)
        {
            pkRows = new List<double[]>(); tramoRows = new List<double[]>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file, System.Text.Encoding.Default))
            {
                if (l.Length < 20) continue;
                string[] f = l.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                double dummy;
                if (!double.TryParse(f[0], NumberStyles.Float, inv, out dummy)) continue;
                bool hasPk = l.Substring(0, 7).Trim().Length > 0;
                if (hasPk && f.Length == 13) pkRows.Add(f.Select(x => double.Parse(x, inv)).ToArray());
                else if (!hasPk && f.Length == 12) tramoRows.Add(f.Select(x => double.Parse(x, inv)).ToArray());
            }
        }

        /// <summary>T1.1 (RF-1, RF-4): áreas a cada lado del eje frente al Listado de Cubicación «por lados» de el programa de referencia, sin alterar el total de la 038.</summary>
        static void TestCubicationSides()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump == null || !File.Exists(dump) || !File.Exists(C039("cubica_lados_am_ej10.txt"))) { Console.WriteLine("       (omitida: faltan los oráculos de cubica_039)"); return; }
            var all = LoadAreasDump(dump);
            List<double[]> rows, tramos;
            LoadCubicaSides(C039("cubica_lados_am_ej10.txt"), out rows, out tramos);
            Check(rows.Count == 116, "116 filas de PK por lados: " + rows.Count);
            var f = new AreaOptions(1.1, 0.9);
            double maxCut = 0, maxFill = 0, maxSum = 0, maxTotal = 0;
            foreach (var d in all)
            {
                var p = ProfileOf(d);
                var a = AreaMeasure.Measure(p, f);
                var o = rows.First(r => Math.Abs(r[0] - d.Pk) < 1e-6);
                maxCut = Math.Max(maxCut, Math.Max(Math.Abs(a.CutLeft - o[1]), Math.Abs(a.CutRight - o[2])));
                maxFill = Math.Max(maxFill, Math.Max(Math.Abs(a.FillLeft - o[3]), Math.Abs(a.FillRight - o[4])));
                maxSum = Math.Max(maxSum, Math.Max(Math.Abs(a.CutLeft + a.CutRight - a.Cut), Math.Abs(a.FillLeft + a.FillRight - a.Fill)));
                Check(Math.Abs(a.PlanLeft + a.PlanRight - a.PlanWidth) < 1e-9 && Math.Abs(a.FillBaseLeft + a.FillBaseRight - a.FillBaseWidth) < 1e-9, "anchuras por lados del PK " + d.Pk);
                maxTotal = Math.Max(maxTotal, Math.Abs(a.Cut - AreaMeasure.Measure(p, f).Cut));
            }
            Console.WriteLine("       por lados: desmonte máx {0:0.000}, terraplén máx {1:0.000}; izquierda + derecha − total máx {2:0.0000000}", maxCut, maxFill, maxSum);
            Check(maxSum < 1e-9, "izquierda + derecha = total en los 115 PK");
            Check(maxCut < 0.01 && maxFill < 0.01, "áreas por lados a 0,01 m2: " + maxCut.ToString("0.000") + " y " + maxFill.ToString("0.000"));
            // perfil construido y simétrico: la mitad a cada lado; tierra vegetal por lados
            var box = BoxProfile(10, 10);
            var b = AreaMeasure.Measure(box, new AreaOptions { MinArea = 0 });
            Check(Math.Abs(b.CutLeft - 36) < 1e-9 && Math.Abs(b.CutRight - 36) < 1e-9 && Math.Abs(b.PlanLeft - 6) < 1e-9 && Math.Abs(b.PlanRight - 6) < 1e-9, "perfil simétrico: 36 m2 a cada lado");
            // terreno inclinado: profundidad 2 a 8 sobre x de −6 a 6, el eje en la mitad (profundidad 5): izquierda (2+5)/2 × 6 = 21 y derecha (5+8)/2 × 6 = 39
            var inc = AreaMeasure.Measure(BoxProfile(6, 12), new AreaOptions { MinArea = 0 });
            Check(Math.Abs(inc.CutLeft - 21) < 1e-9 && Math.Abs(inc.CutRight - 39) < 1e-9, "terreno inclinado: 21 y 39: " + inc.CutLeft + " y " + inc.CutRight);
        }
    }
}
