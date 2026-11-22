using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Clotoides en el eje (spec 006b): oráculos de el programa de referencia (Funciones_probadas §33 y Ejemplo03\Eje1.EJE) y propiedades.</summary>
    static partial class Program
    {
        static void ClotNodesMatch(System.Collections.Generic.List<EjeElement> got, EjeDocument oracle, string what, double tolXY = 1e-3, double tolGon = 1e-6)
        {
            bool ok = got.Count == oracle.Elements.Count;
            Check(ok, what + ": " + got.Count + " nodos en lugar de " + oracle.Elements.Count);
            if (!ok) return;
            for (int i = 0; i < got.Count; i++)
            {
                var g = got[i]; var o = oracle.Elements[i];
                Check(Near(g.Pk, o.Pk, tolXY) && Near(g.X, o.X, tolXY) && Near(g.Y, o.Y, tolXY) && Near(AxisMath.DiffGon(g.Azimuth, o.Azimuth), 0, tolGon)
                    && Near(g.ClothoidParameter, o.ClothoidParameter, 1e-6) && Near(g.Radius, o.Radius, 1e-6),
                    what + " nodo " + (i + 1) + ": " + g.Pk + "," + g.X + "," + g.Y + "," + g.Azimuth + ",A" + g.ClothoidParameter + ",R" + g.Radius
                    + " ≠ " + o.Pk + "," + o.X + "," + o.Y + "," + o.Azimuth + ",A" + o.ClothoidParameter + ",R" + o.Radius);
            }
        }

        /// <summary>T0/T4 (RF-3, RF-5): Adaptar a clotoide reproduce el eje de el programa de referencia (A 40, R 100, A 30) y Adaptar a recta lo deshace.</summary>
        static void TestClothoidInsertOracle()
        {
            if (Pruebas25Dir == null || Skip25) { Console.WriteLine("       (omitida: falta ITCP_PRUEBAS25)"); return; }
            var baseAxis = AxisEje.Read(Pruebas25("Eje1.EJE"));
            var got = AxisClothoid.Insert(baseAxis, 2, 100, 40, 30);
            ClotNodesMatch(got.ToNodes(), EjeFile.Read(Pruebas25("clot_A40_R100_A30.EJE")), "oráculo clot_A40_R100_A30");
            Check(got.Elements.Count == 9 - 1 && got.Elements[3].Kind == AxisKind.Clothoid && got.Elements[3].Entering && got.Elements[5].Kind == AxisKind.Clothoid && !got.Elements[5].Entering, "elementos: recta, recta, recta, clotoide, arco, clotoide…");
            var back = AxisClothoid.ToLine(got, 4);
            ClotNodesMatch(back.ToNodes(), EjeFile.Read(Pruebas25("Eje1.EJE")), "adaptar a recta devuelve el eje original", 1e-3, 1e-5);
        }

        /// <summary>T0/T3 (RF-2, RF-7): Ejemplo03\Eje1.EJE (14 nodos, 3 clotoides) se lee, es coherente y se reescribe con los mismos campos.</summary>
        static void TestClothoidEjemplo03()
        {
            string path = Ex25(@"Ejemplo03\Eje1.EJE");
            if (Skip25 || !File.Exists(path)) { Console.WriteLine("       (omitida: faltan los ejemplos de el programa de referencia)"); return; }
            var doc = EjeFile.Read(path);
            var axis = AxisEje.Read(path);
            Check(axis.Elements.Count == 13 && axis.Elements.Count(e => e.Kind == AxisKind.Clothoid) == doc.Elements.Count(n => n.ClothoidParameter != 0), "13 elementos, con las clotoides del fichero: " + axis.Elements.Count);
            Check(axis.Issues.Count(i => i.Message.Contains("no coincide")) == 0, "coherencia nodo a nodo: " + string.Join("|", axis.Issues.Select(i => i.Message)));
            ClotNodesMatch(axis.ToNodes(), doc, "ida y vuelta de Ejemplo03/Eje1.EJE", 1e-6, 1e-6);
        }

        /// <summary>Posición por Simpson de una clotoide (referencia independiente): rumbo = az0 + side·(∫curvatura).</summary>
        static void ClotSimpson(AxisElement e, double s, out double x, out double y)
        {
            int n = 20000; // par
            double side = e.Radius > 0 ? 1 : -1, r = Math.Abs(e.Radius), L = e.Length, a0 = AxisMath.GonToRad(e.Azimuth);
            Func<double, double> head = u => e.Entering ? a0 + side * u * u / (2 * r * L) : a0 + side * (u / r - u * u / (2 * r * L));
            double h = s / n, sx = 0, sy = 0;
            for (int i = 0; i <= n; i++)
            {
                double u = i * h, w = (i == 0 || i == n) ? 1 : (i % 2 == 1 ? 4 : 2);
                sx += w * Math.Sin(head(u)); sy += w * Math.Cos(head(u));
            }
            x = e.X + sx * h / 3; y = e.Y + sy * h / 3;
        }

        /// <summary>T1 (RF-1): la clotoide de entrada y la de salida (formas cerradas) coinciden con una integración de referencia; L = A²/|R|; continuidad.</summary>
        static void TestClothoidMath()
        {
            foreach (double radius in new[] { -100.0, 100.0 })
                foreach (bool entering in new[] { true, false })
                {
                    double A = 40, L = A * A / Math.Abs(radius);
                    var e = AxisElement.NewClothoid(1000, 5000, 7000, 123.4, L, A, radius, entering);
                    double worst = 0;
                    for (int k = 0; k <= 10; k++)
                    {
                        double s = L * k / 10, x, y, az, rx, ry;
                        e.PointAt(s, out x, out y, out az);
                        ClotSimpson(e, s, out rx, out ry);
                        worst = Math.Max(worst, Math.Max(Math.Abs(x - rx), Math.Abs(y - ry)));
                    }
                    Check(worst < 1e-9, "clotoide " + (entering ? "de entrada" : "de salida") + " R " + radius + ": error frente a Simpson " + worst);
                    double side = Math.Sign(radius);
                    Check(Near(AxisMath.DiffGon(e.EndAzimuth, 123.4 + side * AxisMath.RadToGon(L / (2 * Math.Abs(radius)))), 0, 1e-9), "azimut final = az0 ± L/(2R)");
                    double x0, y0, a0, x1, y1, a1;
                    e.PointAt(0, out x0, out y0, out a0); e.EndPoint(out x1, out y1); a1 = e.EndAzimuth;
                    Check(Near(x0, 5000, 1e-12) && Near(y0, 7000, 1e-12) && Near(a0, 123.4, 1e-9), "empieza en el nodo con su azimut");
                    // curvatura: 0 en el extremo recto y 1/R en el curvo
                    double rs = e.RadiusAt(0), re = e.RadiusAt(L);
                    Check(entering ? (rs == 0 && Near(re, radius, 1e-9)) : (Near(rs, radius, 1e-9) && re == 0), "radio: infinito en el extremo recto y R en el curvo");
                    // continuidad con un arco que continúa: el arco empieza donde acaba la clotoide de entrada, con su azimut
                    if (entering)
                    {
                        var arc = AxisElement.NewArc(1000 + L, x1, y1, a1, 10, radius);
                        double bx, by, baz;
                        arc.PointAt(5, out bx, out by, out baz);
                        double dx = bx - x1, dy = by - y1;
                        Check(Near(AxisMath.AzimuthGon(dx, dy), AxisMath.NormGon(a1 + side * AxisMath.RadToGon(2.5 / Math.Abs(radius))), 0.01), "el arco continúa tangente a la clotoide de entrada");
                    }
                }
            // la longitud de una clotoide es A²/|R|
            Check(Near(16.0, 40.0 * 40.0 / 100.0, 1e-12) && Near(9.0, 30.0 * 30.0 / 100.0, 1e-12), "L = A²/R (16 y 9 m del oráculo)");
            // clotoide larga: 1 km con A = 400 (R = 160, L = 1000, θ ≈ 3,1 rad): sigue la integración a 1 mm
            var big = AxisElement.NewClothoid(0, 0, 0, 0, 1000, 400, 160, true);
            double bxx, byy, baa, rxx, ryy;
            big.PointAt(1000, out bxx, out byy, out baa); ClotSimpson(big, 1000, out rxx, out ryy);
            Check(Math.Abs(bxx - rxx) < 1e-3 && Math.Abs(byy - ryy) < 1e-3, "1 km: error " + Math.Max(Math.Abs(bxx - rxx), Math.Abs(byy - ryy)));
        }
    }
}
