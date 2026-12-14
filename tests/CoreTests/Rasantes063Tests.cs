using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 063 (Rasantes ▸ lo que falta del menú) con los oráculos de el programa de referencia de ITCP_PRUEBAS25\rasantes_063\ (§82 de
        // Funciones_probadas.md): o01 Analizar Puntos, o02 Comparar Rasantes, o04/o05 Copiar Rasante a Terreno, o06 Adaptar a Longitudinal,
        // a01-a03 Rasante Automática; perfiles de prueba A1-A4.LON.

        static readonly CultureInfo Inv063 = CultureInfo.InvariantCulture;
        static string Pr063(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "rasantes_063", name); }
        static bool Have063(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr063(n))); }
        static GradeLine Ras063(string name) { return GradeRas.FromDocument(RasFile.Read(Pr063(name))); }

        static void Lon063(string name, out List<double> pk, out List<double> z)
        {
            var d = LonFile.Read(Pr063(name));
            pk = d.Points.Select(p => p.Pk).ToList(); z = d.Points.Select(p => p.Elevation).ToList();
        }

        /// <summary>Filas numéricas de un listado de el programa de referencia exportado a .txt (columnas separadas por espacios; las celdas vacías se pierden).</summary>
        static List<string[]> Txt063(string name)
        {
            return File.ReadAllLines(Pr063(name), Encoding.UTF8).Select(l => l.Trim()).Where(l => l.Length > 0 && (char.IsDigit(l[0]) || (l[0] == '-' && l.Length > 1 && char.IsDigit(l[1]))))
                .Select(l => l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).ToList();
        }

        static void TestAnalyze063()
        {
            if (!Have063("Solera.RAS", "Solera.LON", "o01_analizar_solera.txt")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\rasantes_063)"); return; }
            var g = Ras063("Solera.RAS");
            List<double> tp, tz; Lon063("Solera.LON", out tp, out tz);
            var ground = GradeAnalysis.Ground(tp, tz);
            // Lista de PK del cuadro de el programa de referencia: intervalo 20 y cinco PK sueltos (dos con más de 3 decimales, que se redondean)
            var pks = GradeAnalysis.PkList(new[] { 50.5, 21.027291, 116.824331, 130, 357 }, g.StartPk, g.EndPk, 20, null);
            var warn = new List<string>();
            var rows = GradeAnalysis.Rows(g, ground, pks, warn);
            var o = Txt063("o01_analizar_solera.txt");
            Check(rows.Count == o.Count, rows.Count + " filas en lugar de " + o.Count);
            var cells = GradeAnalysis.ToTable(rows).Format(false);
            for (int i = 0; i < Math.Min(o.Count, cells.Length); i++)
            {
                var r = o[i]; var c = cells[i]; string at = "PK " + r[0] + ": ";
                Check(c[0] == r[0] && c[1] == r[1], at + "PK y terreno «" + c[0] + "», «" + c[1] + "»");
                // En el PK 0 el programa de referencia tomó la rasante dibujada desde Solera.SEG (1234,053) y no la del .RAS (1234,047): se declara (plan P-1)
                // La roja de el programa de referencia sale de esa rasante del segmento, que se aparta décimas de milímetro del .RAS: ±0,001 (en el PK 140, −0,144482 da −0,145)
                if (i > 0) Check(c[2] == r[2] && Math.Abs(double.Parse(c[3], Inv063) - double.Parse(r[3], Inv063)) < 0.0011, at + "rasante y roja «" + c[2] + "», «" + c[3] + "» en lugar de «" + r[2] + "», «" + r[3] + "»");
                Check(Math.Abs(rows[i].Slope - double.Parse(r[4], Inv063)) < 1e-6, at + "pendiente " + c[4] + " en lugar de " + r[4]);
            }
            Check(warn.Count == 0, "sin avisos: " + string.Join("; ", warn));
            Check(Near(rows[2].Red, rows[2].Ground - rows[2].Elevation, 1e-12), "cota roja = terreno − rasante (D-5)");

            // Lista de PK: unión, redondeo, orden, sin repetir; el intervalo no fuerza el final; fichero con la primera columna
            var l1 = GradeAnalysis.PkList(new[] { 30.0004, 10, 10.0001 }, 0, 45, 15, null);
            Check(l1.SequenceEqual(new[] { 0.0, 10, 15, 30, 45 }), "lista: " + string.Join(", ", l1));
            var l2 = GradeAnalysis.PkList(null, 5, 50, 20, GradeAnalysis.ReadPks("P.K. Z\r\n12.5 100\r\nx\r\n7;3\r\n"));
            Check(l2.SequenceEqual(new[] { 5.0, 7, 12.5, 25, 45 }), "lista con fichero: " + string.Join(", ", l2));
            var w2 = new List<string>();
            var r2 = GradeAnalysis.Rows(g, ground, new List<double> { -5, 10, 400 }, w2);
            Check(r2.Count == 1 && w2.Count == 2, "PK fuera de la rasante: avisos " + w2.Count);
            // Pendiente de cuerda: recta fuera de los acuerdos; en el PK inicial, 0
            Check(GradeAnalysis.ChordSlope(g, 0) == 0 && Near(GradeAnalysis.ChordSlope(g, 50), g.SegmentSlope(1), 1e-12), "pendiente de cuerda en el inicio y en recta");
        }

        static void TestCompare063()
        {
            if (!Have063("Solera.RAS", "Solera2.RAS", "o02_comparar_solera.txt")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\rasantes_063)"); return; }
            var a = Ras063("Solera.RAS"); var b = Ras063("Solera2.RAS");
            var rows = GradeCompare.Rows(a, b, new GradeCompareOptions { Start = a.StartPk, End = a.EndPk, Vertices = true, Interval = 10 });
            var o = Txt063("o02_comparar_solera.txt");
            Check(rows.Count == o.Count, rows.Count + " filas en lugar de " + o.Count);
            var cells = GradeCompare.ToTable(rows, "Solera", "Solera2").Format(false);
            for (int i = 0; i < Math.Min(o.Count, cells.Length); i++)
                Check(cells[i].SequenceEqual(o[i]), "fila " + i + ": " + string.Join(" ", cells[i]) + " en lugar de " + string.Join(" ", o[i]));
            // Solo intervalo, solo vértices, distancias y rasantes que no cubren el rango
            var r1 = GradeCompare.Rows(a, b, new GradeCompareOptions { Start = 100, End = 130, Vertices = false, Interval = 10 });
            Check(r1.Select(r => r.Pk).SequenceEqual(new[] { 100.0, 110, 120, 130 }), "solo intervalo: " + string.Join(", ", r1.Select(r => r.Pk)));
            var r2 = GradeCompare.Rows(a, b, new GradeCompareOptions { Start = 100, End = 200, Vertices = true, Interval = 0, Distances = new List<double> { 150 } });
            Check(r2.Count == 5 && Near(r2[1].Pk, 116.824331, 1e-6) && Near(r2[2].Pk, 150, 1e-9), "vértices y distancias: " + string.Join(", ", r2.Select(r => r.Pk)));
            var shortLine = new GradeLine(); shortLine.Vertices.Add(new GradeVertex(0, 1234)); shortLine.Vertices.Add(new GradeVertex(100, 1235));
            var r3 = GradeCompare.Rows(a, shortLine, new GradeCompareOptions { Start = 90, End = 120, Vertices = false, Interval = 10 });
            Check(double.IsNaN(r3.Last().Z2) && double.IsNaN(r3.Last().Diff) && !double.IsNaN(r3.Last().Z1), "fuera de la rasante 2: celda vacía");
        }

        static void TestToLon063()
        {
            if (!Have063("Solera.RAS", "o04_rasterr_fich_i1.LON", "o05_rasterr_fich_i10.LON")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\rasantes_063)"); return; }
            var g = Ras063("Solera.RAS");
            foreach (var c in new[] { Tuple.Create(1.0, "o04_rasterr_fich_i1.LON"), Tuple.Create(10.0, "o05_rasterr_fich_i10.LON") })
            {
                var pts = GradeToLon.Points(g, g.StartPk, g.EndPk, c.Item1);
                string text = GradeToLon.ToText(pts);
                byte[] want = File.ReadAllBytes(Pr063(c.Item2)), got = Encoding.ASCII.GetBytes(text);
                int diff = 0; while (diff < Math.Min(want.Length, got.Length) && want[diff] == got[diff]) diff++;
                Check(want.SequenceEqual(got), c.Item2 + ": distinto en el byte " + diff + " (" + got.Length + " frente a " + want.Length + ")");
                var back = LonFile.Parse(text, "x.LON");
                Check(back.Points.Count == pts.Count && back.Issues.Count == 0, c.Item2 + ": LonFile lo lee (" + back.Points.Count + " puntos, " + back.Issues.Count + " avisos)");
            }
            var part = GradeToLon.Points(g, 100, 130, 10);
            Check(part.First().Pk == 100 && part.Last().Pk == 130 && part.Any(p => p.Code == "V." && Near(p.Pk, 116.824331, 1e-6)), "tramo 100-130 con el vértice dentro: " + string.Join(", ", part.Select(p => p.Pk + p.Code)));
        }

        static void TestAdapt063()
        {
            if (!Have063("Solera.RAS", "Solera.LON", "o06_adaptar_Solera.RAS")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\rasantes_063)"); return; }
            var g = Ras063("Solera.RAS");
            List<double> tp, tz; Lon063("Solera.LON", out tp, out tz);
            var want = Ras063("o06_adaptar_Solera.RAS");
            var warn = new List<string>();
            var got = GradeAdapt.Adapt(g, tp, tz, want.Vertices[2].Pk, want.Vertices[7].Pk, warn);
            // el programa de referencia deja un vértice duplicado (111,064062 y 111,064): IM-Terra no (D-6)
            var expect = want.Vertices.Where((v, i) => i != 4).ToList();
            Check(got.Vertices.Count == expect.Count, got.Vertices.Count + " vértices en lugar de " + expect.Count + ": " + string.Join(", ", got.Vertices.Select(v => v.Pk.ToString("0.###", Inv063))));
            for (int i = 0; i < Math.Min(expect.Count, got.Vertices.Count); i++)
            {
                var e = expect[i]; var v = got.Vertices[i];
                Check(Near(v.Pk, e.Pk, 1e-4) && Near(v.Elevation, e.Elevation, 1e-4) && Near(v.Parameter, e.Parameter, 1e-6) && Near(v.Tangent, e.Tangent, 6e-4),
                    "vértice " + i + ": " + v.Pk + " " + v.Elevation + " Kv " + v.Parameter + " T " + v.Tangent + " en lugar de " + e.Pk + " " + e.Elevation + " " + e.Parameter + " " + e.Tangent);
            }
            Check(g.Vertices.Count == 7, "la rasante original no cambia");
            bool threw = false;
            try { GradeAdapt.Adapt(g, tp, tz, 120, 110, warn); } catch (ArgumentException) { threw = true; }
            Check(threw, "PK1 ≥ PK2: error");
        }

        static void TestAuto063()
        {
            if (!Have063("A1.LON", "A2.LON", "A3.LON", "A4.LON", "a01_A1_def.RAS")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\rasantes_063)"); return; }
            List<double> tp, tz; Lon063("A1.LON", out tp, out tz);
            var req = new GradeAutoRequest { PkStart = 0, PkEnd = 400, ElevationStart = 100, ElevationEnd = 100, MaxDifference = 1, MaxSlopePercent = 5, MinTangent = 25 };
            var rep = GradeAuto.Run(tp, tz, req);
            var want = Ras063("a01_A1_def.RAS");
            Check(rep.Line.Vertices.Count == 3, "A1: " + rep.Line.Vertices.Count + " vértices");
            for (int i = 0; i < Math.Min(3, rep.Line.Vertices.Count); i++)
            {
                var v = rep.Line.Vertices[i]; var e = want.Vertices[i];
                Check(Near(v.Pk, e.Pk, 1e-6) && Near(v.Elevation, e.Elevation, 1e-6) && Near(v.Parameter, e.Parameter, 1e-3) && Near(v.Tangent, e.Tangent, 1e-3) && Near(v.Sag, e.Sag, 1e-3),
                    "A1 vértice " + i + ": " + v.Pk + " " + v.Elevation + " Kv " + v.Parameter);
            }
            Check(Near(rep.MaxDifference, 2, 1e-6) && Near(rep.MinTangent, 200, 1e-6) && Near(rep.MaxSlopePercent, 4, 1e-6), "A1 informe: " + rep.Summary());
            Check(rep.Summary().Contains("Diferencia máxima: 2.000 (1.000)") && rep.Summary().Contains("Tangente mínima: 200.000 (25.000)") && rep.Summary().Contains("Pendiente máxima: 4.0 (5.0)"), "texto del informe: " + rep.Summary());
            Check(rep.Failures.Count == 1, "A1: incumple solo la diferencia, como el programa de referencia: " + string.Join("; ", rep.Failures));

            foreach (var name in new[] { "A2.LON", "A3.LON", "A4.LON" })
                foreach (double p in new[] { 5.0, 10 })
                {
                    Lon063(name, out tp, out tz);
                    var r = new GradeAutoRequest { PkStart = tp[0], PkEnd = tp[tp.Count - 1], ElevationStart = tz[0], ElevationEnd = tz[tz.Count - 1], MaxDifference = 1, MaxSlopePercent = p, MinTangent = 25 };
                    var a = GradeAuto.Run(tp, tz, r);
                    var vs = a.Line.Vertices;
                    bool increasing = vs.Zip(vs.Skip(1), (x, y) => y.Pk - x.Pk).All(d => d > 1e-6);
                    Check(increasing && Near(vs[0].Elevation, tz[0], 1e-9) && Near(vs[vs.Count - 1].Elevation, tz[tz.Count - 1], 1e-9), name + " p " + p + ": PK crecientes y extremos fijos");
                    Check(a.MaxSlopePercent <= p + 1e-9, name + " p " + p + ": pendiente " + a.MaxSlopePercent);
                    bool ok = a.MaxDifference <= r.MaxDifference + 1e-9 && a.MinTangent >= r.MinTangent - 1e-9;
                    Check(ok == (a.Failures.Count == 0), name + " p " + p + ": el informe dice lo que no cumple: " + a.Summary());
                    Check(GradeCheck.Check(a.Line, 0).Count == 0, name + " p " + p + ": sin solapes de acuerdos");
                }
            bool threw = false;
            try { GradeAuto.Run(tp, tz, new GradeAutoRequest { PkStart = 0, PkEnd = 100, ElevationStart = 100, ElevationEnd = 110, MaxDifference = 1, MaxSlopePercent = 5, MinTangent = 25 }); }
            catch (ArgumentException ex) { threw = ex.Message.Contains("pendiente total"); }
            Check(threw, "pendiente máxima menor que la total: error con el mensaje de el programa de referencia");
        }

        static void TestGradeEdge063()
        {
            var g = new GradeLine(); g.Vertices.Add(new GradeVertex(0, 100)); g.Vertices.Add(new GradeVertex(100, 101));
            var gr = GradeAnalysis.Ground(new[] { 0.0, 50, 50, 100 }, new[] { 99.0, 99.5, 99.6, 100 });
            Check(Near(gr(50), 99.5, 1e-12) && Near(gr(75), 99.8, 1e-12) && double.IsNaN(gr(101)), "terreno con PK repetidos");
            var rows = GradeAnalysis.Rows(g, gr, GradeAnalysis.PkList(null, 0, 100, 25, null), new List<string>());
            Check(rows.Count == 5 && rows[0].Slope == 0 && Near(rows[2].Slope, 0.01, 1e-12) && Near(rows[2].Red, 99.5 - 100.5, 1e-9), "rasante de dos vértices");
            bool t1 = false, t2 = false;
            try { GradeAnalysis.PkList(null, 0, 100, -1, null); } catch (ArgumentException) { t1 = true; }
            try { GradeToLon.Points(g, 0, 100, 0); } catch (ArgumentException) { t2 = true; }
            Check(t1 && t2, "intervalo negativo o 0: error");
            var pts = GradeToLon.Points(g, 0, 100, 30);
            Check(pts.Select(p => p.Pk).SequenceEqual(new[] { 0.0, 30, 60, 90, 100 }) && pts[0].Code == "V." && pts[4].Code == "V." && pts[1].Code == "", "rasante sin acuerdos a .LON");
            var none = GradeCompare.Rows(g, g, new GradeCompareOptions { Start = 200, End = 300, Vertices = true, Interval = 10 });
            Check(none.All(r => double.IsNaN(r.Z1)), "comparar fuera de rango: celdas vacías");
        }
    }
}
