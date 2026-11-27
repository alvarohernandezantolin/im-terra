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


        /// <summary>Áreas medidas de los 116 PK de Ejemplo10 (el último con las superficies por lados del listado de el programa de referencia, que el volcado no trae).</summary>
        static List<ProfileAreas> CubicaAreas116(List<AreasDumpProfile> all, List<double[]> lados)
        {
            var f = new AreaOptions(1.1, 0.9);
            var res = all.Select(d => AreaMeasure.Measure(ProfileOf(d), f)).ToList();
            var last = lados.First(r => Math.Abs(r[0] - 507.067) < 1e-6);
            var lastProfile = AreaMeasure.Measure(ProfileOf(all[all.Count - 1]), f);
            lastProfile.CutLeft = last[1]; lastProfile.CutRight = last[2]; lastProfile.FillLeft = last[3]; lastProfile.FillRight = last[4];
            lastProfile.Cut = last[1] + last[2]; lastProfile.Fill = last[3] + last[4];
            res.Add(lastProfile);
            return res;
        }

        /// <summary>Filas con PK del Listado de Cubicación normal o acumulado (PK + 6 columnas), filas de tramo (3 columnas) y totales del pie.</summary>
        static void LoadCubicaNormal(string file, out List<double[]> pkRows, out List<double[]> tramoRows, out Dictionary<string, double> totals)
        {
            pkRows = new List<double[]>(); tramoRows = new List<double[]>(); totals = new Dictionary<string, double>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(file, System.Text.Encoding.Default))
            {
                string t = l.Trim();
                if (t.StartsWith("Volumen Desmonte")) totals["des"] = double.Parse(t.Split(' ').Last(), inv);
                else if (t.StartsWith("Volumen Terrapl")) totals["ter"] = double.Parse(t.Split(' ').Last(), inv);
                else if (t.StartsWith("Volumen Tierra Vegetal")) totals["veg"] = double.Parse(t.Split(' ').Last(), inv);
                else if (t.StartsWith("Volumen Neto")) totals["neto"] = double.Parse(t.Split(' ').Last(), inv);
                if (l.Length < 20) continue;
                string[] f = t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                double dummy;
                if (!double.TryParse(f[0], NumberStyles.Float, inv, out dummy)) continue;
                bool hasPk = l.Substring(0, 7).Trim().Length > 0;
                if (hasPk && f.Length == 7) pkRows.Add(f.Select(x => double.Parse(x, inv)).ToArray());
                else if (!hasPk && f.Length == 3) tramoRows.Add(f.Select(x => double.Parse(x, inv)).ToArray());
            }
        }

        /// <summary>T1.2 (RF-2): volúmenes acumulados del Listado de Cubicación de Ejemplo10 con áreas medias y prismatoide.</summary>
        static void TestCubicationVolumes()
        {
            string dump = Pruebas25Dir == null ? null : A038("perfiles_dump.txt");
            if (dump == null || !File.Exists(dump) || !File.Exists(C039("cubica_normal_am_ej10.txt"))) { Console.WriteLine("       (omitida: faltan los oráculos de cubica_039)"); return; }
            var all = LoadAreasDump(dump);
            List<double[]> lados, tr0;
            LoadCubicaSides(C039("cubica_lados_am_ej10.txt"), out lados, out tr0);
            var areas = CubicaAreas116(all, lados);
            var pks = all.Select(d => d.Pk).Concat(new[] { 507.067 }).ToList();
            foreach (var m in new[] { new { File = "cubica_normal_am_ej10.txt", Method = SegmentVolumeMethod.AverageAreas }, new { File = "cubica_normal_prisma_ej10.txt", Method = SegmentVolumeMethod.Prismatoid } })
            {
                List<double[]> rows, tramos; Dictionary<string, double> totals;
                LoadCubicaNormal(C039(m.File), out rows, out tramos, out totals);
                Check(rows.Count == 116 && totals.Count == 4, m.File + ": 116 filas y 4 totales");
                var res = CubicationCalc.Build(pks, areas, new CubicationOptions { Method = m.Method }, 0);
                double maxSup = 0, maxCut = 0, maxFill = 0;
                for (int i = 0; i < res.Rows.Count; i++)
                {
                    var o = rows[i]; var r = res.Rows[i];
                    Check(Math.Abs(o[0] - r.Pk) < 1e-6, "PK " + o[0]);
                    maxSup = Math.Max(maxSup, Math.Max(Math.Abs(r.SupCut.Total - o[1]), Math.Abs(r.SupFill.Total - o[2])));
                    maxCut = Math.Max(maxCut, Math.Abs(r.AccCut.Total - o[4])); maxFill = Math.Max(maxFill, Math.Abs(r.AccFill.Total - o[5]));
                }
                Console.WriteLine("       {0}: superficies máx {1:0.000}; volumen acumulado máx desmonte {2:0.000}, terraplén {3:0.000}; totales {4:0.000} / {5:0.000} (listado {6:0.000} / {7:0.000})", m.File, maxSup, maxCut, maxFill, res.TotalCut.Total, res.TotalFill.Total, totals["des"], totals["ter"]);
                Check(maxSup < 0.003, m.File + ": superficies a 0,003");
                Check(maxCut < 0.15 && maxFill < 0.05, m.File + ": volúmenes acumulados de los 116 PK: " + maxCut.ToString("0.000") + " y " + maxFill.ToString("0.000"));
                Check(Math.Abs(res.TotalCut.Total - totals["des"]) < 0.2 && Math.Abs(res.TotalFill.Total - totals["ter"]) < 0.1 && Math.Abs(res.Net - totals["neto"]) < 0.3 && res.TotalVeg.Total == 0, m.File + ": totales del pie");
            }
            // casos analíticos
            Check(Math.Abs(CubicationCalc.Volume(5, 29.508, 26.462, SegmentVolumeMethod.AverageAreas) - 139.925) < 1e-9, "áreas medias del PK 5 de el programa de referencia");
            Check(Math.Abs(CubicationCalc.Volume(5, 29.508, 26.462, SegmentVolumeMethod.Prismatoid) - 139.8551) < 1e-3, "prismatoide del PK 5 de el programa de referencia");
            Check(Math.Abs(CubicationCalc.Volume(6, 0, 9, SegmentVolumeMethod.Prismatoid) - 18) < 1e-12 && Math.Abs(CubicationCalc.Volume(6, 0, 9, SegmentVolumeMethod.AverageAreas) - 27) < 1e-12, "con una superficie 0 el prismatoide es L/3·S y las áreas medias L·S/2");
            Check(CubicationCalc.Volume(6, 4, 4, SegmentVolumeMethod.Prismatoid) == CubicationCalc.Volume(6, 4, 4, SegmentVolumeMethod.AverageAreas), "superficies iguales: los dos métodos coinciden");
            // volúmenes de partida: se suman al total y a los acumulados
            var init = CubicationCalc.Build(pks, areas, new CubicationOptions { InitialCut = 100, InitialFill = 50, InitialTopsoil = 7 }, 0);
            var plain = CubicationCalc.Build(pks, areas, new CubicationOptions(), 0);
            Check(Math.Abs(init.TotalCut.Total - plain.TotalCut.Total - 100) < 1e-9 && Math.Abs(init.TotalFill.Total - plain.TotalFill.Total - 50) < 1e-9 && Math.Abs(init.TotalVeg.Total - 7) < 1e-9 && init.Rows[0].AccCut.Total == 100, "volúmenes de partida");
            Check(Math.Abs(init.TotalCut.Left - plain.TotalCut.Left) < 1e-9, "los volúmenes de partida no entran en los lados");
            Check(ThrowsArg(() => CubicationCalc.Build(new[] { 0.0 }, areas.Take(1).ToList(), new CubicationOptions(), 0)) && ThrowsArg(() => CubicationCalc.Build(pks, areas.Take(3).ToList(), new CubicationOptions(), 0)) && ThrowsArg(() => CubicationCalc.Build(pks, areas, new CubicationOptions(), -1)), "errores de entrada");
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
