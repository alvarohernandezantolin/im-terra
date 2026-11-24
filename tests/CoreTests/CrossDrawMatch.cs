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
                if (!sample.ContainsKey(key)) sample[key] = w.Kind + " «" + w.Text + "» " + string.Join(" ", w.Points.Take(2).Select(q => q.ToString()));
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
