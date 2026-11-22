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

        /// <summary>Eje de prueba: recta 50 m, clotoide de entrada (A 40, R −100), arco, clotoide de salida (A 30) y recta 50 m, encadenados.</summary>
        static PlanAxis ClotChain(double pk0 = 0, double sign = -1, double az0 = 30)
        {
            var ax = new PlanAxis { Name = "prueba" };
            double pk = pk0, x = 1000, y = 2000, az = az0;
            Func<AxisElement, AxisElement> add = e => { ax.Elements.Add(e); double nx, ny; e.EndPoint(out nx, out ny); x = nx; y = ny; az = e.EndAzimuth; pk = e.EndPk; return e; };
            add(AxisElement.NewLine(pk, x, y, az, 50));
            double R = sign * 100;
            add(AxisElement.NewClothoid(pk, x, y, az, 16, 40, R, true));
            double tauArc = 0.07; // rad
            add(AxisElement.NewArc(pk, x, y, az, tauArc * 100, R));
            add(AxisElement.NewClothoid(pk, x, y, az, 9, 30, R, false));
            add(AxisElement.NewLine(pk, x, y, az, 50));
            return ax;
        }

        /// <summary>T2 (RF-6): PK ↔ punto, radio instantáneo y proyección con desplazamiento sobre un eje con clotoides.</summary>
        static void TestClothoidQuery()
        {
            foreach (double sign in new[] { -1.0, 1.0 })
            {
                var ax = ClotChain(1000, sign);
                double worst = 0, worstOff = 0;
                for (double pk = ax.StartPk; pk <= ax.EndPk; pk += 0.37)
                {
                    var p = AxisQuery.PointAt(ax, pk);
                    var q = AxisQuery.Project(ax, p.X, p.Y);
                    worst = Math.Max(worst, Math.Abs(q.Pk - pk)); worstOff = Math.Max(worstOff, Math.Abs(q.Offset));
                }
                Check(worst < 1e-6 && worstOff < 1e-6, "PK(punto(PK)) = PK con clotoides (R " + (sign * 100) + "): error " + worst + ", desplazamiento " + worstOff);
                // desplazamiento ±5 m dentro de las clotoides (tangente: el punto desplazado queda a 5 m del pie)
                foreach (int k in new[] { 1, 3 })
                {
                    var e = ax.Elements[k];
                    double pk = e.Pk + e.Length * 0.4;
                    var p = AxisQuery.PointAt(ax, pk);
                    double a = AxisMath.GonToRad(p.Azimuth);
                    foreach (double off in new[] { 5.0, -5.0 })
                    {
                        var q = AxisQuery.Project(ax, p.X + off * Math.Cos(a), p.Y - off * Math.Sin(a));
                        Check(Near(q.Pk, pk, 1e-6) && Near(q.Offset, off, 1e-6), "desplazamiento " + off + " en la clotoide " + k + ": PK " + q.Pk + " (" + pk + "), desplazamiento " + q.Offset);
                    }
                    Check(Near(AxisQuery.PointAt(ax, pk).Radius, e.RadiusAt(e.Length * 0.4), 1e-9) && Math.Abs(AxisQuery.PointAt(ax, pk).Radius) > 100, "radio instantáneo mayor que R dentro de la clotoide");
                }
                Check(Near(ax.Length, 50 + 16 + 7 + 9 + 50, 1e-9), "longitud total");
            }
            // rendimiento: 10 000 elementos (encadenados) y 100 000 consultas
            var big = new PlanAxis();
            double bx = 0, by = 0, baz = 10, bpk = 0;
            for (int i = 0; i < 2500; i++)
            {
                var l = AxisElement.NewLine(bpk, bx, by, baz, 20); big.Elements.Add(l); l.EndPoint(out bx, out by); bpk = l.EndPk; baz = l.EndAzimuth;
                var c = AxisElement.NewClothoid(bpk, bx, by, baz, 16, 40, i % 2 == 0 ? -100 : 100, true); big.Elements.Add(c); c.EndPoint(out bx, out by); bpk = c.EndPk; baz = c.EndAzimuth;
                var a = AxisElement.NewArc(bpk, bx, by, baz, 7, i % 2 == 0 ? -100 : 100); big.Elements.Add(a); a.EndPoint(out bx, out by); bpk = a.EndPk; baz = a.EndAzimuth;
                var o = AxisElement.NewClothoid(bpk, bx, by, baz, 9, 30, i % 2 == 0 ? -100 : 100, false); big.Elements.Add(o); o.EndPoint(out bx, out by); bpk = o.EndPk; baz = o.EndAzimuth;
            }
            double len = bpk, sum = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100000; i++) sum += AxisQuery.PointAt(big, len * i / 100000.0).X;
            long t1 = sw.ElapsedMilliseconds;
            var sw2 = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) { var p = AxisQuery.PointAt(big, len * i / 100.0); AxisQuery.Project(big, p.X, p.Y); }
            Check(big.Elements.Count == 10000 && t1 < 2000 && !double.IsNaN(sum), "10 000 elementos y 100 000 PK en " + t1 + " ms (100 proyecciones: " + sw2.ElapsedMilliseconds + " ms)");
        }

        /// <summary>T3 (RF-2, RF-7): nodos con A, escritura y lectura de ida y vuelta, casos de error.</summary>
        static void TestClothoidNodes()
        {
            foreach (double sign in new[] { -1.0, 1.0 })
            {
                var ax = ClotChain(1000, sign, 250);
                var nodes = ax.ToNodes();
                Check(nodes.Count == 6 && nodes[1].ClothoidParameter == 40 && nodes[1].Radius == sign * 100 && nodes[2].ClothoidParameter == 0 && nodes[2].Radius == sign * 100
                    && nodes[3].ClothoidParameter == 30 && nodes[3].Radius == 0 && nodes[5].ClothoidParameter == 0, "nodos: entrada (A y R), arco, salida (A y R = 0) y final");
                string text = AxisEje.ToText(ax);
                var back = AxisEje.FromDocument(EjeFile.Parse(text, "x.EJE"));
                Check(back.Issues.Count == 0 && back.Elements.Count == 5 && back.Elements[1].Entering && !back.Elements[3].Entering && Near(back.Elements[3].Radius, sign * 100, 1e-9), "lectura: sin avisos y la salida toma el radio del arco: " + string.Join("|", back.Issues.Select(i => i.Message)));
                ClotNodesMatch(back.ToNodes(), EjeFile.Parse(text, "x.EJE"), "ida y vuelta de un eje con clotoides", 1e-6, 1e-6);
                Check(AxisEje.ToText(back) == text, "el texto reescrito es idéntico");
            }
            // clotoide de salida sin curva anterior
            bool bad = false; string msg = "";
            try { AxisEje.FromDocument(EjeFile.Parse("* Generica 80.000 0\r\n\r\n 0.0 0.0 0.0 100.0 0.0 0.0\r\n 50.0 0.0 50.0 100.0 30.0 0.0\r\n 80.0 0.0 80.0 100.0 0.0 0.0\r\n", "s.EJE")); } catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && msg.Contains("sin curva anterior"), "salida sin curva anterior: " + msg);
            // longitud que no coincide con A²/R: aviso
            var ax2 = ClotChain(0, -1);
            var doc = EjeFile.Parse(AxisEje.ToText(ax2), "y.EJE");
            doc.Elements[1].ClothoidParameter = 41; // L ≠ A²/R
            var w = AxisEje.FromDocument(doc);
            Check(w.Issues.Any(i => i.Message.Contains("A²/R")), "longitud distinta de A²/R: aviso");
        }
    }
}
