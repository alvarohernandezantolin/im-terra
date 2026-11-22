using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de consultas del eje en planta (spec 006a, RF-4 y RF-6).</summary>
    static partial class Program
    {
        static PlanAxis OracleAxis()
        {
            List<double> ox, oy, ob; List<AxisIssue> iss; int ins;
            AxisBuilder.InsertCurves(new[] { 0.0, 100, 200, 300 }, new[] { 0.0, 0, 50, 50 }, null, 200, out ox, out oy, out ob, out iss, out ins);
            return AxisFrom(ox.ToArray(), oy.ToArray(), ob.ToArray(), 1000);
        }

        /// <summary>T2 (RF-4, RF-6): PK, punto, proyección, desplazamiento, listados y rendimiento.</summary>
        static void TestAxisQuery()
        {
            var a = OracleAxis(); // PK 1000 a 1308,408
            var p0 = AxisQuery.PointAt(a, a.Elements[1].Pk);
            Check(Near(p0.X, 52.7864045, 1e-6) && Near(p0.Y, 0, 1e-6) && Near(p0.Azimuth, 100, 1e-6) && Near(p0.Radius, -200, 1e-9), "PointAt en el inicio del arco (nodo 2 del oráculo)");
            var p1 = AxisQuery.PointAt(a, a.Elements[2].Pk);
            Check(Near(p1.X, 142.2291236, 1e-5) && Near(p1.Y, 21.1145618, 1e-5) && Near(p1.Azimuth, 70.48327646, 1e-6) && Near(p1.Radius, 0, 1e-12), "PointAt en el inicio de la recta tras el arco (nodo 3)");
            var pm = AxisQuery.PointAt(a, 1100); // dentro del primer arco
            Check(pm.Element == 1 && Near(pm.Radius, -200, 1e-6) && pm.Azimuth < 100 && pm.Azimuth > 70.48, "PointAt dentro del arco: azimut intermedio");

            // PK(punto(PK)) = PK y desplazamiento 0, en todo el eje
            bool ok = true; string why = "";
            for (double pk = 1000; pk <= a.EndPk; pk += 3.7)
            {
                var p = AxisQuery.PointAt(a, pk); var q = AxisQuery.Project(a, p.X, p.Y);
                if (!Near(q.Pk, pk, 1e-6) || !Near(q.Offset, 0, 1e-6)) { ok = false; why = pk + " → " + q.Pk + " / " + q.Offset; break; }
            }
            Check(ok, "PK(punto(PK)) = PK y desplazamiento 0: " + why);
            Check(Near(a.Length, a.EndPk - a.StartPk, 1e-9), "longitud = fin - inicio");

            // desplazamiento con signo: positivo a la derecha del sentido del PK
            var pa = AxisQuery.PointAt(a, 1020); // recta con azimut 100 (hacia el Este): la derecha es el Sur
            var right = AxisQuery.Project(a, pa.X, pa.Y - 5); var left = AxisQuery.Project(a, pa.X, pa.Y + 5);
            Check(Near(right.Offset, 5, 1e-9) && Near(left.Offset, -5, 1e-9) && Near(right.Pk, 1020, 1e-9), "desplazamiento +5 a la derecha y -5 a la izquierda en recta");
            // en un arco (giro a izquierdas): el centro queda a la izquierda → desplazamiento negativo hacia el centro
            double cx, cy; a.Elements[1].Center(out cx, out cy);
            var pb = AxisQuery.PointAt(a, 1100);
            double ux = cx - pb.X, uy = cy - pb.Y, ul = Math.Sqrt(ux * ux + uy * uy);
            var inside = AxisQuery.Project(a, pb.X + ux / ul * 10, pb.Y + uy / ul * 10);
            Check(Near(inside.Pk, 1100, 1e-6) && Near(inside.Offset, -10, 1e-6), "proyección en un arco hacia el centro: desplazamiento -10 (" + inside.Offset + ")");
            var outside = AxisQuery.Project(a, pb.X - ux / ul * 10, pb.Y - uy / ul * 10);
            Check(Near(outside.Offset, 10, 1e-6), "hacia fuera del arco: +10");
            var atCenter = AxisQuery.Project(a, cx, cy);
            Check(atCenter.Element >= 0 && Near(Math.Abs(atCenter.Offset), 200, 1e-6), "punto en el centro del arco: distancia R (" + atCenter.Offset + ")");

            // fuera de los extremos
            var before = AxisQuery.Project(a, -10, 0);
            Check(Near(before.Pk, 990, 1e-9) && Near(before.Excess, -10, 1e-9) && Near(before.Offset, 0, 1e-9) && before.Element == -1, "antes del inicio: PK 990, exceso -10");
            var after = AxisQuery.Project(a, 310, 55);
            Check(Near(after.Pk, a.EndPk + 10, 1e-9) && Near(after.Excess, 10, 1e-9) && Near(after.Offset, -5, 1e-9), "tras el final: prolongación, desplazamiento " + after.Offset);
            var pExt = AxisQuery.PointAt(a, a.EndPk + 25);
            Check(Near(pExt.X, 325, 1e-6) && Near(pExt.Y, 50, 1e-6) && Near(pExt.Excess, 25, 1e-9), "PointAt fuera del eje prolonga la tangente");

            // equidistante de dos elementos: se toma el primero
            var corner = AxisFrom(new[] { 0.0, 100, 100 }, new[] { 0.0, 0, 100 }, null);
            var eq = AxisQuery.Project(corner, 150, -50);
            Check(eq.Element == 0 && Near(eq.Pk, 100, 1e-9), "equidistante: primer elemento");

            // listados
            string el = AxisReport.Elements(a);
            Check(el.Contains("Eje Eje1") && el.Split('\n').Length >= 7 && el.Contains("Arco") && el.Contains("Recta") && el.Contains("-200.000"), "listado de elementos");
            string pts = AxisReport.Points(a, 1000, 1100, 25);
            // 1000, 1025, 1050, 1075, 1100 + inicio del arco 1052,786 + cabecera
            Check(pts.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).Length == 1 + 6, "listado por intervalo: 5 + 1 punto singular");
            bool bad = false; try { AxisReport.Points(a, 0, 100, 10); } catch (ArgumentException) { bad = true; }
            Check(bad, "intervalo fuera del eje: error");
            bad = false; try { AxisReport.Points(a, 1000, 1100, 0); } catch (ArgumentException) { bad = true; }
            Check(bad, "intervalo 0: error");

            // rendimiento RNF-2: 10 000 elementos y 100 000 consultas de PK
            int n = 10001; var xs = new double[n]; var ys = new double[n];
            for (int i = 0; i < n; i++) { xs[i] = i * 10.0; ys[i] = (i % 2) * 3.0; }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var big = AxisFrom(xs, ys, null);
            double acc = 0, bl = big.Length;
            for (int i = 0; i < 100000; i++) acc += AxisQuery.PointAt(big, big.StartPk + (bl - 1e-6) * i / 100000.0).X;
            sw.Stop();
            Check(big.Elements.Count == 10000 && sw.ElapsedMilliseconds <= 2000 && acc > 0, "10 000 elementos y 100 000 PK en " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
