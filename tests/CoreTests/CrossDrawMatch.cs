using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Comparación de un <see cref="DrawPlan"/> con un volcado de el programa de referencia (spec 034b): por tipo, capa, texto y posición.</summary>
    static partial class Program
    {
        static XYZ KeyPoint(DrawPrim p)
        {
            if (p.Kind == DrawKind.Text && (p.HJust != 0 || p.VJust != 0) && p.Points.Count > 1) return p.Points[1];
            return p.Points.Count > 0 ? p.Points[0] : new XYZ(0, 0, 0);
        }

        static bool Near(XYZ a, XYZ b, double tol) { return Math.Abs(a.X - b.X) <= tol && Math.Abs(a.Y - b.Y) <= tol; }

        static bool PrimMatches(DrawPrim got, DrawPrim want, double tol)
        {
            if (got.Kind != want.Kind || !string.Equals(got.Layer, want.Layer, StringComparison.OrdinalIgnoreCase)) return false;
            switch (want.Kind)
            {
                case DrawKind.Text:
                    return got.Text == want.Text && Math.Abs(got.Height - want.Height) <= 1e-3 && Near(KeyPoint(got), KeyPoint(want), tol);
                case DrawKind.Line:
                    return (Near(got.Points[0], want.Points[0], tol) && Near(got.Points[1], want.Points[1], tol)) || (Near(got.Points[0], want.Points[1], tol) && Near(got.Points[1], want.Points[0], tol));
                case DrawKind.Circle:
                    return Near(got.Points[0], want.Points[0], tol) && Math.Abs(got.Radius - want.Radius) <= 1e-3;
                case DrawKind.Insert:
                    return got.BlockName == want.BlockName && Near(got.Points[0], want.Points[0], tol);
                case DrawKind.Point:
                    return Near(got.Points[0], want.Points[0], tol);
                default:
                    if (got.Points.Count != want.Points.Count) return false;
                    bool fwd = true, rev = true;
                    for (int i = 0; i < got.Points.Count; i++)
                    {
                        if (!Near(got.Points[i], want.Points[i], tol)) fwd = false;
                        if (!Near(got.Points[i], want.Points[got.Points.Count - 1 - i], tol)) rev = false;
                    }
                    return fwd || rev;
            }
        }

        /// <summary>Primitivas esperadas sin pareja en el plan obtenido (y cuántas sobran), por «TIPO;CAPA».</summary>
        static List<string> DrawMismatches(DrawPlan got, DrawPlan want, double tol, out int unmatchedWant, out int extraGot)
        {
            var byKey = got.Items.GroupBy(DrawPlan.Key).ToDictionary(g => g.Key, g => g.ToList());
            var used = new HashSet<DrawPrim>();
            var report = new Dictionary<string, int>();
            var sample = new Dictionary<string, string>();
            unmatchedWant = 0;
            foreach (var w in want.Items)
            {
                string key = DrawPlan.Key(w);
                List<DrawPrim> cand;
                DrawPrim hit = null;
                if (byKey.TryGetValue(key, out cand))
                    foreach (var g in cand) if (!used.Contains(g) && PrimMatches(g, w, tol)) { hit = g; break; }
                if (hit != null) { used.Add(hit); continue; }
                unmatchedWant++;
                int n; report.TryGetValue(key, out n); report[key] = n + 1;
                if (!sample.ContainsKey(key)) sample[key] = ""; if (n < 8) { string near = ""; if (byKey.TryGetValue(key, out cand) && cand.Count > 0 && w.Kind == DrawKind.Text) { var kp = KeyPoint(w); var nn = cand.OrderBy(g => Math.Abs(KeyPoint(g).X - kp.X) + Math.Abs(KeyPoint(g).Y - kp.Y)).First(); near = " → «" + nn.Text + "» " + KeyPoint(nn) + " rot " + nn.Rotation.ToString("0.0000") + " j" + nn.HJust + "/" + nn.VJust + " (esperado rot " + w.Rotation.ToString("0.0000") + " j" + w.HJust + "/" + w.VJust + ")"; } sample[key] += (n > 0 ? "; " : "") + "«" + w.Text + "» " + KeyPoint(w) + near; }
            }
            extraGot = got.Items.Count(g => !used.Contains(g));
            return report.OrderBy(k => k.Key).Select(k => k.Key + " sin pareja: " + k.Value + " (p. ej. " + sample[k.Key] + ")").ToList();
        }

        /// <summary>Compara un plan con un volcado filtrando por prefijo de capa; devuelve el texto del informe o null si coincide.</summary>
        static string CompareToOracle(DrawPlan got, string csv, Func<DrawPrim, bool> filter, double tol)
        {
            var want = new DrawPlan(); want.AddRange(LoadDrawCsv(csv).Items.Where(filter));
            var gotF = new DrawPlan(); gotF.AddRange(got.Items.Where(filter));
            int uw, eg;
            var rep = DrawMismatches(gotF, want, tol, out uw, out eg);
            if (uw == 0 && eg == 0) return null;
            return uw + " sin pareja y " + eg + " de más sobre " + want.Count + ": " + string.Join(" | ", rep);
        }

        static DrawPlan BuildSolera8(CrossDrawOptions o, string title = "Solera8")
        {
            var doc = TraFile.Read(T034b("Solera8.TRA"));
            return CrossDrawer.Build(doc, o, new XYZ(434.8444, 144, 0), title);
        }

        /// <summary>T1.2 (RF-2): título, terreno, eje y textos del perfil frente a la matriz por defecto de el programa de referencia (d05b, partes TEXTO, TERRENO y EJE).</summary>
        static void TestDrawTerrain()
        {
            if (Pruebas25Dir == null || !File.Exists(T034b("d05b_proyectar_pol.csv"))) return;
            var plan = BuildSolera8(new CrossDrawOptions { Rows = 4, Columns = 2 });
            string rep = CompareToOracle(plan, T034b("d05b_proyectar_pol.csv"), p => p.Layer == "PERTRAN-TEXTO" || p.Layer == "PERTRAN-TERRENO" || p.Layer == "PERTRAN-EJE", 0.01);
            Check(rep == null, "título, PK, terreno y eje: " + rep);
        }

        /// <summary>T3.1 (RF-4): cotas, distancias y pendientes sobre el perfil, con círculos, frente a d02b.</summary>
        static void TestDrawOnProfile()
        {
            if (Pruebas25Dir == null || !File.Exists(T034b("d02b_perfil_marcas.csv"))) return;
            var o = new CrossDrawOptions { Rows = 4, Columns = 2, ElevationsOnProfile = true, DistancesOnProfile = true, SlopesOnProfile = true, VerticalProfileTexts = true, CircleMarks = true, GuitarReferenceLines = true };
            string rep = CompareToOracle(BuildSolera8(o), T034b("d02b_perfil_marcas.csv"), p => p.Layer.StartsWith("PERTRAN-", StringComparison.Ordinal), 0.01);
            Check(rep == null, "elementos sobre el perfil (d02b): " + rep);
        }

        static TraDocument DrawDoc3()
        {
            var d = new TraDocument();
            for (int i = 0; i < 3; i++)
            {
                var p = new TraProfile { Pk = 10 * i };
                foreach (var q in new[] { new[] { -6.0, 100.0 }, new[] { -2.0, 101 }, new[] { 0.0, 100.5 }, new[] { 3.0, 102 }, new[] { 6.0, 101.5 } })
                    p.Points.Add(new TraPoint { Offset = q[0], Elevation = q[1] + i * 0.1, Layer = "REF" });
                d.Profiles.Add(p);
            }
            return d;
        }

        /// <summary>T2.2 (RF-3): textos y guitarra configurables con casos construidos.</summary>
        static void TestDrawOptionsConfigurable()
        {
            var doc = DrawDoc3(); var org = new XYZ(0, 0, 0);
            var basic = CrossDrawer.Build(doc, new CrossDrawOptions(), org, "T");
            var cb = basic.CountsByKindLayer();
            Check(cb["POLYLINE;PERTRAN-TERRENO"] == 3 && cb["LINE;PERTRAN-EJE"] == 3 && cb["TEXT;PERTRAN-GUITARRA_N"] == 3, "3 perfiles: terreno, eje y Zt");
            Check(basic.OnLayer("PERTRAN-TEXTO").Any(p => p.Text == "P.K.=  10.000 - Perfil nº 2"), "texto del PK y del número");
            var noPk = CrossDrawer.Build(doc, new CrossDrawOptions { ShowPk = false }, org, "T");
            Check(noPk.OnLayer("PERTRAN-TEXTO").Any(p => p.Text == "Perfil nº 2") && !noPk.OnLayer("PERTRAN-TEXTO").Any(p => p.Text.StartsWith("P.K.")), "sin PK solo el número");
            var noG = CrossDrawer.Build(doc, new CrossDrawOptions { Guitar = false }, org, "T");
            Check(!noG.OnLayer("PERTRAN-GUITARRA").Any() && noG.OnLayer("PERTRAN-TERRENO").Count() == 3, "sin guitarra no hay capa de guitarra");
            var oneRow = CrossDrawer.Build(doc, new CrossDrawOptions { GuitarElevations = false, GuitarCodes = false }, org, "T");
            Check(oneRow.OnLayer("PERTRAN-GUITARRA").Count(p => p.Kind == DrawKind.Text && p.Text == "Distancias") == 3 && !oneRow.OnLayer("PERTRAN-GUITARRA").Any(p => p.Text == "Cota Terreno"), "una sola fila de guitarra");
            var pref = CrossDrawer.Build(doc, new CrossDrawOptions { LayerPrefix = "MIO" }, org, "T");
            Check(pref.Items.Where(p => p.Kind != DrawKind.Point || true).All(p => p.Layer.StartsWith("MIO-")), "prefijo de capa configurable");
            var hor = CrossDrawer.Build(doc, new CrossDrawOptions { GuitarVertical = false }, org, "T");
            Check(hor.OnLayer("PERTRAN-GUITARRA").Where(p => p.Kind == DrawKind.Text && p.Text.Length > 0 && p.Text != "Distancias" && p.Text != "Cota Terreno" && p.Text != "Códigos").All(p => p.Rotation == 0 && p.HJust == 1), "texto horizontal de la guitarra");
            var ov = CrossDrawer.Build(doc, new CrossDrawOptions { OverlapControl = 5 }, org, "T");
            Check(ov.OnLayer("PERTRAN-GUITARRA").Count(p => p.Kind == DrawKind.Text && p.Rotation > 1) < basic.OnLayer("PERTRAN-GUITARRA").Count(p => p.Kind == DrawKind.Text && p.Rotation > 1), "el control de solapes quita marcas cercanas");
            var dp = CrossDrawer.Build(doc, new CrossDrawOptions { ShowPartialDistance = true }, org, "T");
            Check(dp.OnLayer("PERTRAN-TEXTO").Count(p => p.Text.StartsWith("DP=")) == 3 && dp.OnLayer("PERTRAN-TEXTO").Any(p => p.Text == "DP=10.000"), "distancia parcial");
            var dec = CrossDrawer.Build(doc, new CrossDrawOptions { TextDecimals = 1 }, org, "T");
            Check(dec.OnLayer("PERTRAN-TEXTO").Any(p => p.Text == "P.K.=  10.0 - Perfil nº 2"), "decimales de los textos");
            var iv = CrossDrawer.Build(doc, new CrossDrawOptions { Marks = GuitarMarks.Interval, MarkInterval = 4 }, org, "T");
            var dists = iv.OnLayer("PERTRAN-GUITARRA").Where(p => p.Kind == DrawKind.Text && p.Rotation > 1).Select(p => p.Text).Distinct().ToList();
            Check(dists.Contains("-6.000") && dists.Contains("0.000") && dists.Contains("6.000") && dists.Contains("4.000") && dists.Contains("-4.000"), "marcas a intervalo 4: extremos, eje y múltiplos");
        }

        /// <summary>Formato de números de el programa de referencia (C «%.nf» exacto, empates al par, sin «-0.00»).</summary>
        static void TestDrawNumberFormat()
        {
            Check(CrossDrawer.F(1234.125, 2) == "1234.12", "1234.125 → 1234.12 (empate exacto al par)");
            Check(CrossDrawer.F(1234.105, 2) == "1234.11", "1234.105 → 1234.11 (el binario está por encima)");
            Check(CrossDrawer.F(-0.001, 2) == "0.00", "-0.001 con 2 decimales → 0.00");
            Check(CrossDrawer.F(-0.001, 3) == "-0.001", "-0.001 con 3 decimales");
            Check(CrossDrawer.F(-0.0, 3) == "-0.000", "el cero negativo del fichero conserva el signo");
            Check(CrossDrawer.F(0.5, 0) == "0" && CrossDrawer.F(1.5, 0) == "2" && CrossDrawer.F(2.5, 0) == "2", "empates a 0 decimales al par");
            Check(CrossDrawer.F(1234567.891, 3) == "1234567.891" && CrossDrawer.F(0.0004, 3) == "0.000", "valores corrientes");
        }

        /// <summary>T2.1 (RF-2): guitarra por defecto frente a d05b (capas GUITARRA y GUITARRA_N).</summary>
        static void TestDrawGuitar()
        {
            if (Pruebas25Dir == null || !File.Exists(T034b("d05b_proyectar_pol.csv"))) return;
            var plan = BuildSolera8(new CrossDrawOptions { Rows = 4, Columns = 2 });
            string rep = CompareToOracle(plan, T034b("d05b_proyectar_pol.csv"), p => p.Layer == "PERTRAN-GUITARRA" || p.Layer == "PERTRAN-GUITARRA_N", 0.01);
            Check(rep == null, "guitarra por defecto: " + rep);
            // Marcas por intervalo (d01b): extremos y eje
            var o = new CrossDrawOptions { Rows = 4, Columns = 2, Marks = GuitarMarks.Interval, MarkInterval = 20 };
            var plan2 = BuildSolera8(o);
            string rep2 = CompareToOracle(plan2, T034b("d01b_defecto.csv"), p => p.Layer.StartsWith("PERTRAN-GUITARRA", StringComparison.Ordinal), 0.01);
            Check(rep2 == null, "guitarra con marcas a intervalo 20 (d01b): " + rep2);
        }
    }
}
