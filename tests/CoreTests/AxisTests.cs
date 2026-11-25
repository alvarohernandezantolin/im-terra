using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas del eje en planta (spec 006a): oráculos de el programa de referencia (_pruebas\eje006) y casos construidos.</summary>
    static partial class Program
    {
        static PlanAxis AxisFrom(double[] x, double[] y, double[] b, double pk0 = 0, bool closed = false)
        {
            return AxisBuilder.FromVertices(x, y, b, pk0, closed);
        }

        static void AxisNodesMatch(List<EjeElement> got, EjeDocument oracle, string what)
        {
            bool ok = got.Count == oracle.Elements.Count;
            Check(ok, what + ": " + got.Count + " nodos en lugar de " + oracle.Elements.Count);
            if (!ok) return;
            for (int i = 0; i < got.Count; i++)
            {
                var g = got[i]; var o = oracle.Elements[i];
                Check(Near(g.Pk, o.Pk, 1e-3) && Near(g.X, o.X, 1e-3) && Near(g.Y, o.Y, 1e-3) && Near(g.Azimuth, o.Azimuth, 1e-6) && Near(g.Radius, o.Radius, 1e-6),
                    what + " nodo " + (i + 1) + ": " + g.Pk + "," + g.X + "," + g.Y + "," + g.Azimuth + "," + g.Radius
                    + " ≠ " + o.Pk + "," + o.X + "," + o.Y + "," + o.Azimuth + "," + o.Radius);
            }
        }

        /// <summary>T1 (RF-1 a RF-3): construcción, tangencias y curvas con los oráculos de el programa de referencia.</summary>
        static void TestAxisBuild()
        {
            // recta + arco (bulge 0,41421356, giro a izquierdas, R 50) + recta
            var x = new[] { 0.0, 100, 150, 150 }; var y = new[] { 0.0, 0, 50, 150 }; var b = new[] { 0.0, 0.41421356, 0, 0 };
            var a = AxisFrom(x, y, b);
            Check(a.Elements.Count == 3 && a.Elements[1].Kind == AxisKind.Arc && a.Issues.Count == 0, "recta-arco-recta: 3 elementos sin avisos (" + a.Issues.Count + ")");
            Check(Near(a.Elements[1].Radius, -50, 1e-6) && Near(a.Elements[1].Length, 50 * Math.PI / 2, 1e-6) && Near(a.Elements[1].Azimuth, 100, 1e-6), "arco a izquierdas R 50, longitud y azimut");
            Check(Near(a.Length, 278.53981634, 1e-6) && Near(a.EndPk, 278.53981634, 1e-6), "longitud total");
            if (Pruebas25Dir != null && !Skip25)
                AxisNodesMatch(a.ToNodes(), EjeFile.Read(Pruebas25(@"eje006\recta_arco_recta.EJE")), "oráculo recta_arco_recta");

            // arco a derechas: el radio es positivo
            var ar = AxisFrom(new[] { 0.0, 100, 150 }, new[] { 0.0, 0, -50 }, new[] { 0.0, -0.41421356, 0 });
            Check(Near(ar.Elements[1].Radius, 50, 1e-6) && Near(ar.Elements[1].EndAzimuth, 200, 1e-6) && ar.Issues.Count == 0, "arco a derechas R +50, azimut final 200");

            // curvas insertadas: oráculo de 4 vértices rectos con R = 200
            var vx = new[] { 0.0, 100, 200, 300 }; var vy = new[] { 0.0, 0, 50, 50 };
            List<double> ox, oy, ob; List<AxisIssue> iss; int ins;
            AxisBuilder.InsertCurves(vx, vy, null, 200, out ox, out oy, out ob, out iss, out ins);
            Check(ins == 2 && iss.Count == 0 && ox.Count == 6, "InsertCurves: 2 curvas, 6 vértices (" + ins + "/" + ox.Count + ")");
            var c = AxisFrom(ox.ToArray(), oy.ToArray(), ob.ToArray());
            Check(c.Elements.Count == 5 && c.Issues.Count == 0 && Near(c.Length, 308.40806048, 1e-6), "con curvas: 5 elementos, tangente, longitud " + c.Length);
            if (Pruebas25Dir != null && !Skip25)
                AxisNodesMatch(c.ToNodes(), EjeFile.Read(Pruebas25(@"eje006\rectas_curvas.EJE")), "oráculo rectas_curvas");

            // el radio no cabe: T = 200·tan(Δ/2) supera la mitad de un tramo
            AxisBuilder.InsertCurves(vx, vy, null, 1000, out ox, out oy, out ob, out iss, out ins);
            Check(ins == 0 && iss.Count == 2 && ox.Count == 4, "radio que no cabe: sin curvas y 2 avisos (" + iss.Count + ")");
            // vértices colineales: no se tocan
            AxisBuilder.InsertCurves(new[] { 0.0, 50, 100 }, new[] { 0.0, 0, 0 }, null, 100, out ox, out oy, out ob, out iss, out ins);
            Check(ins == 0 && iss.Count == 0 && ox.Count == 3, "colineales sin curva");
            // giro a derechas: bulge negativo
            AxisBuilder.InsertCurves(new[] { 0.0, 100, 100 }, new[] { 0.0, 0, -100 }, null, 30, out ox, out oy, out ob, out iss, out ins);
            Check(ins == 1 && ob[1] < 0 && Near(ob[1], -Math.Tan(Math.PI / 8), 1e-9), "giro a derechas: bulge negativo -tan(Δ/4)");

            // tangencias: quiebro de 100 gon avisado, el eje se construye igual (D-C)
            var q = AxisFrom(new[] { 0.0, 100, 100 }, new[] { 0.0, 0, 100 }, null, 1000);
            Check(q.Elements.Count == 2 && q.Issues.Count == 1 && q.Issues[0].Message.Contains("100") && Near(q.Issues[0].Pk, 1100, 1e-9) && Near(q.StartPk, 1000, 1e-9),
                "quiebro: aviso en el PK 1100 con diferencia 100 gon: " + string.Join("|", q.Issues.Select(i => i.Message)));
            // tangente dentro de la tolerancia: sin aviso
            Check(AxisFrom(new[] { 0.0, 100, 200 }, new[] { 0.0, 0, 0.00001 }, null).Issues.Count == 0, "desviación por debajo de 0,0001 gon: sin aviso");

            // casos límite
            var co = AxisFrom(new[] { 0.0, 10, 10, 20 }, new[] { 0.0, 0, 0, 0 }, null);
            Check(co.Elements.Count == 2 && co.Issues.Count == 1 && co.Issues[0].Message.Contains("coincidentes"), "vértices coincidentes: se omite y se avisa");
            var semi = AxisFrom(new[] { 0.0, 100 }, new[] { 0.0, 0 }, new[] { 1.0, 0 });
            Check(Near(semi.Elements[0].Radius, -50, 1e-9) && Near(semi.Length, 50 * Math.PI, 1e-9) && Near(AxisMath.DiffGon(semi.Elements[0].EndAzimuth, 0), 0, 1e-6), "semicircunferencia: R 50, azimut final 0");
            var mas = AxisFrom(new[] { 0.0, 100 }, new[] { 0.0, 0 }, new[] { 3.0, 0 }); // θ = 4·atan 3 ≈ 5,0 rad (> semicircunferencia)
            Check(mas.Elements[0].Length > 50 * Math.PI && mas.Elements[0].Radius < 0, "arco mayor que una semicircunferencia");
            Check(Near(AxisFrom(new[] { 0.0, 100 }, new[] { 0.0, 0 }, null, -250).StartPk, -250, 1e-9), "PK inicial negativo");
            var cl = AxisFrom(new[] { 0.0, 100, 100, 0 }, new[] { 0.0, 0, 100, 100 }, null, 0, true);
            Check(cl.Elements.Count == 4 && cl.Issues.Any(i => i.Message.Contains("cerrada")), "polilínea cerrada: cierre y aviso");
            var cross = AxisFrom(new[] { 0.0, 100, 100, 0 }, new[] { 0.0, 100, 0, 100 }, null);
            Check(cross.Issues.Any(i => i.Message.Contains("se corta")), "eje que se corta a sí mismo: aviso");
            bool threw = false; try { AxisFrom(new[] { 5.0 }, new[] { 5.0 }, null); } catch (ArgumentException) { threw = true; }
            Check(threw, "un solo vértice: error");
            threw = false; try { AxisFrom(new[] { 5.0, 5.0 }, new[] { 5.0, 5.0 }, null); } catch (ArgumentException) { threw = true; }
            Check(threw, "todos los vértices coinciden: error");
            threw = false; try { AxisFrom(new[] { 0.0, double.NaN }, new[] { 0.0, 1 }, null); } catch (ArgumentException) { threw = true; }
            Check(threw, "valor no finito: error");
        }
    }
}
