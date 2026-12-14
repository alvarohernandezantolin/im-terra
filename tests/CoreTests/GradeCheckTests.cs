using System;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Validaciones y listado de la rasante (spec 006c, RF-4 y RF-6).</summary>
    static partial class Program
    {
        static GradeLine GradeSimple(double kv1, double kv2)
        {
            var g = new GradeLine { Name = "prueba" };
            g.Vertices.Add(new GradeVertex(0, 100));
            g.Vertices.Add(new GradeVertex(100, 102) { Curve = kv1 > 0 ? GradeCurve.Parabolic : GradeCurve.None, Parameter = kv1 });
            g.Vertices.Add(new GradeVertex(200, 99) { Curve = kv2 > 0 ? GradeCurve.Parabolic : GradeCurve.None, Parameter = kv2 });
            g.Vertices.Add(new GradeVertex(300, 101));
            for (int i = 0; i < g.Vertices.Count; i++) GradeCurves.Refresh(g, i);
            return g;
        }

        /// <summary>T2.1 (RF-4): PK, extremos con acuerdo, solapes y pendiente máxima.</summary>
        static void TestGradeCheck()
        {
            Check(GradeCheck.Check(GradeSimple(1000, 1500), 12).Count == 0, "rasante correcta: sin avisos");

            // solape: T1 = 1000·0,05/2 = 25 y T2 = 5000·0,05/2 = 125 → 150 > 100
            var s = GradeCheck.Check(GradeSimple(1000, 5000), 12);
            Check(s.Count >= 1 && s.Any(i => i.Message.StartsWith("Solape de ") && i.Value > 0), "solape detectado con valor: " + string.Join("|", s.Select(i => i.Message)));
            // T de un vértice interior mayor que el tramo hasta el extremo
            var e = GradeSimple(0, 8000);
            Check(GradeCheck.Check(e, 0).Any(i => i.Message.StartsWith("Solape")), "tangente mayor que el tramo hasta el extremo");

            var d = GradeSimple(1000, 1500); d.Vertices[2].Pk = 100;
            Check(GradeCheck.Check(d, 0).Any(i => i.Message.StartsWith("PK repetido")), "PK repetido");
            d.Vertices[2].Pk = 50;
            Check(GradeCheck.Check(d, 0).Any(i => i.Message.StartsWith("PK decreciente")), "PK decreciente");

            var x = GradeSimple(1000, 1500); x.Vertices[0].Curve = GradeCurve.Parabolic; x.Vertices[0].Parameter = 100;
            Check(GradeCheck.Check(x, 0).Any(i => i.Message.Contains("primer vértice")), "extremo con acuerdo");

            var st = GradeSimple(1000, 1500); st.Vertices[2].Elevation = 70;
            Check(GradeCheck.Check(st, 12).Any(i => i.Message.StartsWith("Pendiente de ")), "pendiente máxima superada");
            Check(!GradeCheck.Check(st, 0).Any(i => i.Message.StartsWith("Pendiente de ")), "máximo 0: no se comprueba");
            Check(GradeCheck.Check(new GradeLine(), 12).Count == 1, "rasante vacía: un aviso");
        }

        /// <summary>T2.2 (RF-6): listado de vértices, tangencias e intervalo, con cota roja.</summary>
        static void TestGradeReport()
        {
            var g = GradeCircAsym();
            var rows = GradeReport.Rows(g, true, true, 0, null);
            // 4 vértices + 2·2 tangencias
            Check(rows.Count == 8 && rows[0].Kind == "Inicio" && rows[rows.Count - 1].Kind == "Fin", "filas: " + rows.Count);
            var v2 = rows.First(r => r.Kind == "Vértice" && Near(r.Pk, 100, 1e-9));
            Check(Near(v2.Elevation, 101.688, 1.5e-3) && v2.Parameter == 1000 && Near(v2.Tangent, 24.999, 1e-9), "fila del vértice: cota sobre la curva");
            Check(rows.Zip(rows.Skip(1), (a, b) => a.Pk <= b.Pk).All(b => b), "ordenadas por PK");
            var iv = GradeReport.Rows(g, false, false, 20, null);
            Check(iv.Count == 16 && Near(iv[1].Pk, 20, 1e-9), "intervalo de 20: 16 filas (" + iv.Count + ")");

            // cota roja: terreno plano a 100 → terreno − rasante (spec 063, D-5)
            var rr = GradeReport.Rows(g, false, false, 50, pk => 100.0);
            double mf, mc, pf, pc;
            GradeReport.RedExtremes(rr, out mf, out mc, out pf, out pc);
            Check(Near(rr.First(r => Near(r.Pk, 50, 1e-9)).Red, 100 - 101, 1e-9) && mf < -1.5 && mc > 0 && Near(mc, 100 - 99.46875, 1e-9) && Near(pc, 200, 1e-9),
                "cota roja: terraplén " + mf + " en " + pf + ", desmonte " + mc + " en " + pc);
            var nan = GradeReport.Rows(g, false, false, 100, pk => pk < 150 ? double.NaN : 100.0);
            Check(double.IsNaN(nan[0].Red) && !double.IsNaN(nan[nan.Count - 1].Red), "terreno NaN se salta");
            string txt = GradeReport.ToText(g, rr);
            Check(txt.Contains("Cota roja") && txt.Contains("Máximo terraplén") && txt.Contains("Máximo desmonte"), "texto con cota roja");
            Check(!GradeReport.ToText(g, GradeReport.Rows(g, true, true, 0, null)).Contains("Cota roja"), "sin terreno: sin columnas de cota roja");
        }

        /// <summary>T2.3 (RF-3, RNF-2): casos límite y rendimiento.</summary>
        static void TestGradeLimits()
        {
            var two = new GradeLine();
            two.Vertices.Add(new GradeVertex(0, 10)); two.Vertices.Add(new GradeVertex(100, 20));
            Check(Near(GradeQuery.ElevationAt(two, 50), 15, 1e-12) && Near(GradeQuery.SlopeAt(two, 50), 0.1, 1e-12), "dos vértices: recta");
            Check(double.IsNaN(GradeQuery.ElevationAt(new GradeLine(), 0)), "rasante vacía: NaN");
            var flat = GradeSimple(1000, 0); flat.Vertices[1].Elevation = 100; flat.Vertices[2].Elevation = 100; // Δi = 0 en el vértice 1
            GradeCurves.Refresh(flat, 1);
            Check(flat.Vertices[1].Tangent == 0 && !double.IsNaN(GradeQuery.ElevationAt(flat, 100)), "Δi = 0: tangente 0 y evaluación finita");

            var big = new GradeLine();
            for (int i = 0; i < 1000; i++)
                big.Vertices.Add(new GradeVertex(i * 100.0, 100 + 10 * Math.Sin(i * 0.7)) { Curve = i > 0 && i < 999 ? GradeCurve.Parabolic : GradeCurve.None, Parameter = i > 0 && i < 999 ? 500 : 0 });
            for (int i = 0; i < 1000; i++) GradeCurves.Refresh(big, i);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            double sum = 0;
            for (int i = 0; i < 100000; i++) sum += GradeQuery.ElevationAt(big, i * 0.999);
            Check(sw.ElapsedMilliseconds < 2000 && !double.IsNaN(sum), "100 000 evaluaciones en 1 000 vértices: " + sw.ElapsedMilliseconds + " ms");
        }

        /// <summary>T6.1 (RF-10): muestreo para dibujar la rasante.</summary>
        static void TestGradeSample()
        {
            var g = GradeCircAsym();
            System.Collections.Generic.List<double> pk, z;
            GradeQuery.Sample(g, 2, out pk, out z);
            Check(pk.Count == z.Count && pk.Count > 20 && Near(pk[0], 0, 0) && Near(pk[pk.Count - 1], 300, 0), "muestreo: " + pk.Count + " puntos de 0 a 300");
            Check(Enumerable.Range(1, pk.Count - 1).All(i => pk[i] > pk[i - 1]), "PK estrictamente crecientes");
            Check(pk.Any(p => Near(p, 100, 1e-9)) && pk.Any(p => Near(p, 100 - 24.999, 1e-9)) && pk.Any(p => Near(p, 237.5, 1e-9)), "incluye vértices y tangencias");
            Check(Enumerable.Range(0, pk.Count).All(i => Near(z[i], GradeQuery.ElevationAt(g, pk[i]), 1e-12)), "cotas = evaluación");
            GradeQuery.Sample(new GradeLine(), 2, out pk, out z);
            Check(pk.Count == 0, "rasante vacía: sin puntos");
        }
    }
}
