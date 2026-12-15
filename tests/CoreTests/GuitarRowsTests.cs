using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Filas de la guitarra (spec 035, RF-4). Oráculo: volcado de la guitarra <c>REF</c> de el programa de referencia (<c>_pruebas\guitarras_035\solera_REF.csv</c>, 25/11/2026).</summary>
    static partial class Program
    {
        sealed class OracleText { public string Text, Layer; public double X, Y, H, Rot, X11, Y11; }

        static List<OracleText> LoadGuitarOracle()
        {
            if (Pruebas25Dir == null) return null;
            string f = Pruebas25(Path.Combine("guitarras_035", "solera_REF.csv"));
            if (!File.Exists(f)) return null;
            var res = new List<OracleText>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string line in File.ReadAllLines(f, System.Text.Encoding.GetEncoding(1252)))
            {
                var p = line.Split(';');
                if (p.Length < 8 || p[0] != "TEXT" || !p[1].StartsWith("PERLONG-GUIT")) continue;
                double x11 = 0, y11 = 0;
                var q = p[7].Split(',');
                if (q.Length == 2) { x11 = double.Parse(q[0], inv); y11 = double.Parse(q[1], inv); }
                res.Add(new OracleText { Text = p[2], Layer = p[1], X = double.Parse(p[3], inv), Y = double.Parse(p[4], inv), H = double.Parse(p[5], inv), Rot = double.Parse(p[6], inv), X11 = x11, Y11 = y11 });
            }
            return res;
        }

        const double GuitX0 = 557.652, GuitY0 = 34.584, GuitRow = 16;

        /// <summary>Fila (0 = la de abajo) de un texto del volcado, o -1 si no es de la guitarra.</summary>
        static int OracleRow(OracleText t)
        {
            int r = (int)Math.Floor((t.Y - GuitY0) / GuitRow);
            return r >= 0 && r < 7 ? r : -1;
        }

        static GuitarData OracleData(List<OracleText> txt, out List<OracleText> origin, out List<OracleText> terrain, out List<OracleText> grade)
        {
            var inv = CultureInfo.InvariantCulture;
            Func<int, List<OracleText>> row = r => txt.Where(t => t.Layer == "PERLONG-GUIT-LINEASEP" && OracleRow(t) == r && char.IsDigit(t.Text[0])).OrderBy(t => t.X).ToList();
            origin = row(1); terrain = row(2); grade = row(3);
            var d = new GuitarData { Terrain = new GuitarLine(), Grade = new GuitarLine() };
            d.Marks = origin.Select(t => Math.Round(t.X - GuitX0, 3)).ToList();
            double last = double.NaN;
            foreach (var t in terrain) { double m = Math.Round(t.X - GuitX0, 3); if (m != last) d.Terrain.Add(m, double.Parse(t.Text, inv)); last = m; }
            last = double.NaN;
            foreach (var t in grade) { double m = Math.Round(t.X - GuitX0, 3); if (m != last) d.Grade.Add(m, double.Parse(t.Text, inv)); last = m; }
            return d;
        }

        /// <summary>T2.1 (RF-4): cotas, distancias y parciales como en el programa de referencia.</summary>
        static void TestGuitarRowsBasic()
        {
            var txt = LoadGuitarOracle();
            if (txt == null) { Console.WriteLine("  (sin el volcado de la guitarra REF: se omite)"); return; }
            List<OracleText> origin, terrain, grade;
            var data = OracleData(txt, out origin, out terrain, out grade);
            Check(data.Marks.Count == 63 && origin.Count == 63, "63 marcas del oráculo: " + data.Marks.Count);
            Func<GuitarElementType, GuitarElement> el = t => GuitarDefinition.NewElement(t);
            Func<List<GuitarCell>, List<string>> texts = cs => cs.Select(c => c.Text).ToList();

            var t0 = GuitarRows.Compute(el(GuitarElementType.Terrain), data, null);
            Check(texts(t0).SequenceEqual(terrain.Select(t => t.Text)), "cotas de terreno iguales a las de el programa de referencia (" + t0.Count + ")");
            var g0 = GuitarRows.Compute(el(GuitarElementType.Grade), data, null);
            Check(texts(g0).SequenceEqual(grade.Select(t => t.Text)), "cotas de rasante iguales a las de el programa de referencia (" + g0.Count + ")");
            var o0 = GuitarRows.Compute(el(GuitarElementType.OriginDistance), data, null);
            Check(o0.Count == 63 && o0.Zip(origin, (c, t) => Math.Abs(double.Parse(c.Text, CultureInfo.InvariantCulture) - double.Parse(t.Text, CultureInfo.InvariantCulture)) < 0.0011).All(b => b), "distancias a origen iguales (≤ 1,1 mm; " + o0.Count + ")");
            var part = txt.Where(t => t.Layer == "PERLONG-GUIT-LINEASEP" && OracleRow(t) == 0 && char.IsDigit(t.Text[0])).OrderBy(t => t.X).ToList();
            var p0 = GuitarRows.Compute(el(GuitarElementType.PartialDistance), data, null);
            for (int q = 0; q < Math.Min(p0.Count, part.Count); q++) if (Math.Abs(double.Parse(p0[q].Text, CultureInfo.InvariantCulture) - double.Parse(part[q].Text, CultureInfo.InvariantCulture)) >= 0.0011) Console.WriteLine("    parcial " + q + " mine " + p0[q].Text + " el programa de referencia " + part[q].Text + " en " + (part[q].X - GuitX0));
            Check(part.Count == 47 && p0.Count == 47 && p0.Zip(part, (c, t) => Math.Abs(double.Parse(c.Text, CultureInfo.InvariantCulture) - double.Parse(t.Text, CultureInfo.InvariantCulture)) < 0.0011).All(b => b), "distancias parciales iguales (≤ 1,1 mm; " + p0.Count + " frente a " + part.Count + ")");
            Check(p0.Zip(part, (c, t) => Math.Abs(c.D - (t.X - GuitX0)) < 0.0011).All(b => b), "las parciales se sitúan en el extremo final del tramo");

            // Sin datos: avisa y no calcula
            var w = new List<string>();
            Check(GuitarRows.Compute(el(GuitarElementType.Grade), new GuitarData { Marks = { 0, 10 } }, w).Count == 0 && w.Count == 1, "sin rasante: aviso");
            Check(GuitarRows.Compute(el(GuitarElementType.Terrain), new GuitarData { Marks = { 0, 10 }, Terrain = new GuitarLine().Add(0, 5).Add(5, 6) }, null).Count == 1, "una marca fuera del terreno no da texto");
            var d2 = new GuitarData { Marks = { 0, 3, 3, 10 }, Terrain = new GuitarLine().Add(0, 100).Add(10, 110), Terrain2 = new GuitarLine().Add(0, 90).Add(10, 91), StartPk = 1230 };
            var e2 = el(GuitarElementType.Terrain); e2.Second = true;
            Check(texts(GuitarRows.Compute(e2, d2, null)).SequenceEqual(new[] { "90.000", "90.300", "90.300", "91.000" }), "segundo terreno");
            Check(texts(GuitarRows.Compute(el(GuitarElementType.Kilometrage), d2, null)).First() == "1+230.000", "kilometraje");
            var e3 = el(GuitarElementType.Distance3D); e3.Decimals = 3;
            var k3 = GuitarRows.Compute(e3, d2, null);
            Check(k3.Last().Text == Math.Sqrt(200).ToString("F3", CultureInfo.InvariantCulture), "distancia 3D de un terreno recto: " + k3.Last().Text);
            Check(GuitarRows.F(-0.0004, 3) == "0.000", "sin «-0.000»");
        }

        /// <summary>T2.2 (RF-4): rojas y pendientes como en el programa de referencia.</summary>
        static void TestGuitarRowsRedSlopes()
        {
            var txt = LoadGuitarOracle();
            if (txt == null) { Console.WriteLine("  (sin el volcado de la guitarra REF: se omite)"); return; }
            var inv = CultureInfo.InvariantCulture;
            List<OracleText> origin, terrain, grade;
            var data = OracleData(txt, out origin, out terrain, out grade);
            var fill = txt.Where(t => OracleRow(t) == 4 && char.IsDigit(t.Text[0])).OrderBy(t => t.X).ToList();
            var cut = txt.Where(t => OracleRow(t) == 5 && char.IsDigit(t.Text[0])).OrderBy(t => t.X).ToList();
            var fc = GuitarRows.Compute(GuitarDefinition.NewElement(GuitarElementType.FillRed), data, null);
            var cc = GuitarRows.Compute(GuitarDefinition.NewElement(GuitarElementType.CutRed), data, null);
            Check(fc.Count + cc.Count == data.Marks.Count, "en cada marca sale una roja, de terraplén o de desmonte: " + fc.Count + " + " + cc.Count);
            // Las marcas no ambiguas (diferencia redondeada mayor que 3,5 mm) caen en la misma fila y con el mismo valor (≤ 1,1 mm por el redondeo de las cotas)
            int checkedN = 0, bad = 0;
            foreach (double m in data.Marks.Distinct())
            {
                double diff = data.Grade.ZAt(m) - data.Terrain.ZAt(m);
                if (Math.Abs(diff) < 0.0035) continue;
                var inFill = fill.Where(t => Math.Abs(t.X - GuitX0 - m) < 0.0004).ToList();
                var inCut = cut.Where(t => Math.Abs(t.X - GuitX0 - m) < 0.0004).ToList();
                var mine = (diff > 0 ? fc : cc).Where(c => Math.Abs(c.D - m) < 1e-9).ToList();
                var other = (diff > 0 ? cc : fc).Where(c => Math.Abs(c.D - m) < 1e-9).ToList();
                var theirs = diff > 0 ? inFill : inCut;
                checkedN++;
                if (other.Count != 0 || mine.Count != theirs.Count || mine.Count == 0 || Math.Abs(double.Parse(mine[0].Text, inv) - double.Parse(theirs[0].Text, inv)) > 0.0011) { bad++; Console.WriteLine("    marca " + m + " dif " + diff + " mine " + string.Join(",", mine.Select(c => c.Text)) + " other " + other.Count + " el programa de referencia " + string.Join(",", theirs.Select(c => c.Text))); }
            }
            Check(checkedN > 20 && bad == 0, "rojas iguales a las de el programa de referencia en las " + checkedN + " marcas no ambiguas (" + bad + " distintas)");
            Check(fc.Concat(cc).All(c => double.Parse(c.Text, inv) >= 0), "las rojas son positivas");

            // Pendientes: el programa de referencia usa la pendiente de la alineación de la rasante (rectas entre vértices), no la de la curva acordada [APP §46]; el oráculo da las seis
            var sl = txt.Where(t => t.Layer == "PERLONG-GUIT-LINEA" && t.Text.StartsWith("i = ")).ToList();
            Check(sl.Count == 6, "seis textos de pendiente en el oráculo");
            Func<OracleText, double> centre = t => (t.Rot > 1 ? t.X : t.X11) - GuitX0;
            var segs = sl.OrderBy(centre).Select(t => new { t, d = double.Parse(t.Text.Substring(t.Text.IndexOf("d = ") + 4), inv), i = double.Parse(t.Text.Substring(4, t.Text.IndexOf('%') - 4), inv) }).ToList();
            var gd = new GuitarData { GradeSlopes = new List<GuitarSlopeSpan>() };
            double acc = 0;
            foreach (var s in segs) { gd.GradeSlopes.Add(new GuitarSlopeSpan { D0 = acc, D1 = acc + s.d, SlopePercent = s.i }); acc += s.d; }
            var slopes = GuitarRows.Compute(GuitarDefinition.NewElement(GuitarElementType.Slopes), gd, null);
            Check(slopes.Count == 6 && slopes.Select(c => c.Text).SequenceEqual(segs.Select(s => s.t.Text)), "pendientes: texto idéntico al de el programa de referencia «i = …%  d = …»: " + string.Join(" | ", slopes.Select(s => s.Text)));
            Check(Math.Abs(acc - 358.333) < 0.002 && slopes.All(s => s.IsSpan), "los tramos suman el perfil (" + acc + ")");
            // Sin tramos dados: se usan los segmentos de la polilínea de la rasante
            var poly = GuitarRows.Compute(GuitarDefinition.NewElement(GuitarElementType.Slopes), new GuitarData { Grade = new GuitarLine().Add(0, 100).Add(50, 101).Add(80, 100.5) }, null);
            Check(poly.Count == 2 && poly[0].Text == "i = 2.0000%  d = 50.000" && poly[1].Text == "i = -1.6667%  d = 30.000", "pendientes de la polilínea: " + string.Join(" | ", poly.Select(s => s.Text)));
        }

        /// <summary>T2.3 (RF-4): elementos con eje, ángulos, usuario y parámetros con casos construidos (sin oráculo).</summary>
        static void TestGuitarRowsOthers()
        {
            Func<GuitarElementType, GuitarElement> el = t => GuitarDefinition.NewElement(t);
            var g = new GuitarLine().Add(0, 100).Add(10, 101).Add(20, 101).Add(30, 99);
            var t = new GuitarLine().Add(0, 100.5).Add(30, 100.5);
            var d = new GuitarData { Marks = { 0, 10, 20, 30 }, Grade = g, Terrain = t, StartPk = 0, ProfileNumber = "Perfil nº 3", CodeAt = m => "C" + m };
            var ga = GuitarRows.Compute(el(GuitarElementType.GradeAngles), d, null);
            Check(ga.Count == 2 && ga[0].D == 10 && ga[0].Text.EndsWith("º") && double.Parse(ga[0].Text.TrimEnd('º'), CultureInfo.InvariantCulture) < 0, "ángulo de rasante en un vértice interior (disminuye la pendiente)");
            var sd = GuitarRows.Compute(el(GuitarElementType.SlopeDifference), d, null);
            Check(sd.Count == 2 && sd[0].Text == "-10.000%" && sd[1].Text == "-20.000%", "diferencia de pendientes: " + string.Join(",", sd.Select(c => c.Text)));
            var gt = GuitarRows.Compute(el(GuitarElementType.GradeTerrain), d, null);
            Check(gt.Count == 4 && gt[1].Text == "101.000/100.500", "cota rasante/terreno");
            var ts = GuitarRows.Compute(el(GuitarElementType.TerrainSlopes), d, null);
            Check(ts.Count == 3 && ts.All(c => c.Text == "0.000%" && c.IsSpan), "pendiente del terreno por tramos");
            Check(GuitarRows.Compute(el(GuitarElementType.ProfileNumber), d, null)[0].Text == "Perfil nº 3", "numeración");
            Check(GuitarRows.Compute(el(GuitarElementType.Codes), d, null).Select(c => c.Text).SequenceEqual(new[] { "C0", "C10", "C20", "C30" }), "códigos");
            var u = el(GuitarElementType.User); u.Text = "X";
            Check(GuitarRows.Compute(u, d, null).All(c => c.Text == "X") && GuitarRows.Compute(u, d, null).Count == 4, "usuario");
            var p = el(GuitarElementType.Parametric); p.Text = "%P/%D/%Z";
            Check(GuitarRows.Compute(p, d, null)[1].Text == "0+010.000/10.000/100.500", "parámetros: " + GuitarRows.Compute(p, d, null)[1].Text);
            // Con eje
            var ax = new GuitarData { Marks = { 0, 50, 100 }, Axis = m => new GuitarAxisInfo { Radius = m < 50 ? 0 : -300, Cant = m < 50 ? -2 : 7, Widening = m < 50 ? 0 : 0.5, AzimuthDeg = m < 50 ? 10 : 10 + (m - 50) * 0.1 } };
            Check(GuitarRows.Compute(el(GuitarElementType.Curvature), ax, null).Select(c => c.Text).SequenceEqual(new[] { "R=300", "R=300" }), "curvatura: solo en curva");
            Check(GuitarRows.Compute(el(GuitarElementType.Cant), ax, null).Select(c => c.Text).SequenceEqual(new[] { "-2.00%", "7.00%", "7.00%" }), "peralte");
            Check(GuitarRows.Compute(el(GuitarElementType.Widening), ax, null).Count == 2, "sobreancho solo donde hay");
            Check(GuitarRows.Compute(el(GuitarElementType.TurnAngles), ax, null).Count == 1, "ángulo de giro solo donde cambia el acimut (vértice en 50)");
            var w = new List<string>();
            Check(GuitarRows.Compute(el(GuitarElementType.Curvature), new GuitarData { Marks = { 0 } }, w).Count == 0 && w.Count == 1 && w[0].Contains("eje"), "sin eje: aviso");
            var refData = GuitarDefinition.Template("REF");
            Check(GuitarRows.Missing(refData, new GuitarData { Marks = { 0 }, Terrain = new GuitarLine().Add(0, 1) }).Count >= 3, "elementos de rasante sin rasante: avisos");
            Check(GuitarRows.Compute(new GuitarElement { Type = GuitarElementType.Unsupported }, d, null).Count == 0, "no soportado: sin celdas");
        }
    }
}
