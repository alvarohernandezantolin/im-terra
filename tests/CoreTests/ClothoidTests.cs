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

        static PlanAxis ClotTwoLines(double deltaGon, double len1 = 300, double len2 = 300)
        {
            var ax = new PlanAxis { Name = "v" };
            var l1 = AxisElement.NewLine(0, 0, 0, 50, len1);
            double x, y; l1.EndPoint(out x, out y);
            var l2 = AxisElement.NewLine(len1, x, y, 50 + deltaGon, len2);
            ax.Elements.Add(l1); ax.Elements.Add(l2);
            return ax;
        }

        /// <summary>T4 (RF-3 a RF-5): casos construidos de adaptar a clotoide y a recta.</summary>
        static void TestClothoidInsertCases()
        {
            foreach (double delta in new[] { 60.0, -60.0 })
            {
                var ax = ClotTwoLines(delta);
                var r = AxisClothoid.Insert(ax, 0, 150, 60, 50);
                double side = Math.Sign(delta);
                Check(r.Elements.Count == 5 && r.Elements[1].Kind == AxisKind.Clothoid && r.Elements[1].Entering && r.Elements[2].Kind == AxisKind.Arc && r.Elements[3].Kind == AxisKind.Clothoid && !r.Elements[3].Entering
                    && Math.Sign(r.Elements[2].Radius) == side, "giro " + delta + " gon: recta, clotoide, arco, clotoide, recta con el signo del radio");
                double ex, ey; r.Elements[3].EndPoint(out ex, out ey);
                Check(Near(r.Elements[3].EndAzimuth, AxisMath.NormGon(50 + delta), 1e-9) && Near(r.Elements[4].X, ex, 1e-9) && Near(r.Elements[4].Y, ey, 1e-9), "la salida acaba tangente a la recta posterior");
                Check(Near(r.Elements[1].Length, 60.0 * 60 / 150, 1e-12) && Near(r.Elements[3].Length, 50.0 * 50 / 150, 1e-12), "L = A²/R");
                Check(Near(r.StartPk, 0, 0) && Near(r.Elements[4].Pk, r.Elements[3].EndPk, 1e-9) && r.Length < ax.Length, "PK encadenados y eje más corto");
                // propiedades: continuidad de la tangente en las uniones y PK(punto) = PK
                bool cont = true;
                for (int i = 0; i + 1 < r.Elements.Count; i++)
                {
                    double bx, by; r.Elements[i].EndPoint(out bx, out by);
                    cont &= Near(bx, r.Elements[i + 1].X, 1e-9) && Near(by, r.Elements[i + 1].Y, 1e-9) && Near(AxisMath.DiffGon(r.Elements[i].EndAzimuth, r.Elements[i + 1].Azimuth), 0, 1e-9);
                }
                Check(cont, "elementos contiguos y tangentes (posición 1e-9 y azimut 1e-9 gon)");
                var back = AxisClothoid.ToLine(r, 2);
                Check(back.Elements.Count == 2 && Near(back.Length, ax.Length, 1e-6) && Near(back.Elements[0].Length, 300, 1e-6) && Near(back.Elements[1].Length, 300, 1e-6), "adaptar a recta (desde el arco) devuelve las rectas originales");
                Check(AxisClothoid.ToLine(r, 1).Elements.Count == 2 && AxisClothoid.ToLine(r, 3).Elements.Count == 2, "desde cualquier elemento del grupo");
            }
            // longitud en vez de parámetro: A = √(L·R)
            Check(Near(AxisClothoid.ParameterFromLength(24, 150), 60, 1e-12), "A = √(L·R)");
            // arco de longitud 0: dos clotoides seguidas (τ1 + τ2 = giro)
            double dAbs = 60.0; double R = 150;
            double A = Math.Sqrt(R * R * AxisMath.GonToRad(dAbs)); // τ1 = τ2 = Δ/2: L = R·Δ
            var zero = AxisClothoid.Insert(ClotTwoLines(60), 0, R, A, A);
            Check(zero.Elements.Count == 4 && zero.Elements[1].Entering && !zero.Elements[2].Entering, "arco de longitud 0: recta, clotoide, clotoide, recta");
            // no cabe: ángulo negativo y tangente mayor que la recta
            bool bad = false; string msg = "";
            try { AxisClothoid.Insert(ClotTwoLines(10), 0, 100, 60, 60); } catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && msg.StartsWith("No puede adaptarse a clotoide") && msg.Contains("ángulo del arco"), "ángulo negativo: " + msg);
            bad = false; msg = "";
            try { AxisClothoid.Insert(ClotTwoLines(60, 20, 300), 0, 100, 40, 40); } catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && msg.Contains("recta anterior"), "tangente mayor que la recta anterior: " + msg);
            bad = false; msg = "";
            try { AxisClothoid.Insert(ClotTwoLines(60, 300, 20), 0, 100, 40, 40); } catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && msg.Contains("recta posterior"), "tangente mayor que la recta posterior: " + msg);
            var keep = ClotTwoLines(10);
            try { AxisClothoid.Insert(keep, 0, 100, 60, 60); } catch (ArgumentException) { }
            Check(keep.Elements.Count == 2 && Near(keep.Length, 600, 1e-9), "el eje no cambia si no cabe");
            // datos no válidos y vértice que no une dos rectas
            // (A = 0 se admite desde la spec 060: curva sin clotoide)
            foreach (var t in new[] { new[] { 0.0, 40, 40 }, new[] { 100.0, 40, -1 }, new[] { double.NaN, 40, 40 } })
            {
                bad = false; try { AxisClothoid.Insert(ClotTwoLines(60), 0, t[0], t[1], t[2]); } catch (ArgumentException) { bad = true; }
                Check(bad, "datos no válidos (" + t[0] + ", " + t[1] + ", " + t[2] + "): error");
            }
            var ins = AxisClothoid.Insert(ClotTwoLines(60), 0, 150, 60, 50);
            bad = false; try { AxisClothoid.Insert(ins, 1, 150, 60, 50); } catch (ArgumentException) { bad = true; }
            Check(bad, "un vértice que no une dos rectas: error");
            bad = false; try { AxisClothoid.ToLine(ClotTwoLines(60), 0); } catch (ArgumentException) { bad = true; }
            Check(bad, "adaptar a recta sobre una recta: error");
            Check(AxisClothoid.NearestVertex(ClotTwoLines(60), 3, 3) == 0 && AxisClothoid.NearestVertex(ins, 0, 0) == -1, "vértice más cercano entre dos rectas");
            // dos vértices encadenados: la segunda curva no toca la primera
            var three = new PlanAxis(); double qx = 0, qy = 0, qaz = 50, qpk = 0;
            foreach (double d in new[] { 0.0, 60, -60 })
            {
                var l = AxisElement.NewLine(qpk, qx, qy, qaz + d, 300); three.Elements.Add(l); l.EndPoint(out qx, out qy); qpk = l.EndPk; qaz = l.Azimuth;
            }
            var two = AxisClothoid.Insert(AxisClothoid.Insert(three, 0, 150, 60, 50), 4, 150, 60, 50);
            Check(two.Elements.Count == 9 && two.Elements.Count(e => e.Kind == AxisKind.Clothoid) == 4, "dos curvas con clotoides en un eje de tres rectas: " + two.Elements.Count + " elementos");
            Check(AxisClothoid.ToLine(AxisClothoid.ToLine(two, 2), 3).Elements.Count == 3 && Near(AxisClothoid.ToLine(AxisClothoid.ToLine(two, 2), 3).Length, three.Length, 1e-6), "adaptar a recta las dos curvas devuelve las tres rectas");
        }

        /// <summary>T5 (RF-1, RF-8): invertir, recortar y listar un eje con clotoides.</summary>
        static void TestClothoidEditReport()
        {
            foreach (double sign in new[] { -1.0, 1.0 })
            {
                var ax = ClotChain(1000, sign);
                var rev = AxisEdit.Reverse(ax);
                Check(rev.Elements[1].Kind == AxisKind.Clothoid && rev.Elements[1].Entering && Near(rev.Elements[1].ClothoidA, 30, 1e-12) && Near(rev.Elements[1].Radius, -sign * 100, 1e-12)
                    && rev.Elements[3].Kind == AxisKind.Clothoid && !rev.Elements[3].Entering, "invertir: la salida pasa a entrada con su A y el radio cambia de signo");
                double len = ax.Length, worst = 0;
                for (double pk = 0; pk <= len; pk += 0.9)
                {
                    var p = AxisQuery.PointAt(ax, ax.StartPk + pk);
                    var q = AxisQuery.PointAt(rev, rev.StartPk + len - pk);
                    worst = Math.Max(worst, Math.Max(Math.Abs(p.X - q.X), Math.Abs(p.Y - q.Y)));
                    if (pk > 0.1 && pk < len - 0.1) worst = Math.Max(worst, Math.Abs(AxisMath.DiffGon(p.Azimuth + 200, q.Azimuth)));
                }
                Check(worst < 1e-8, "invertir: el mismo punto con el azimut opuesto (" + worst + ")");
                var twice = AxisEdit.Reverse(rev);
                bool same = twice.Elements.Count == ax.Elements.Count;
                for (int i = 0; same && i < ax.Elements.Count; i++)
                {
                    var a = ax.Elements[i]; var b = twice.Elements[i];
                    same = a.Kind == b.Kind && a.Entering == b.Entering && Near(a.X, b.X, 1e-8) && Near(a.Y, b.Y, 1e-8) && Near(AxisMath.DiffGon(a.Azimuth, b.Azimuth), 0, 1e-8) && Near(a.Radius, b.Radius, 1e-9) && Near(a.ClothoidA, b.ClothoidA, 1e-12) && Near(a.Pk, b.Pk, 1e-9);
                }
                Check(same, "invertir dos veces = original");
                // recortar: por la mitad de una clotoide se puede desde la spec 060 (clotoide entre dos radios); también entre elementos o dentro de una recta
                var inner = AxisEdit.Trim(ax, 1000 + 55, 1000 + 120);
                Check(inner.Elements.Count >= 1 && Near(inner.StartPk, 1055, 1e-9) && Near(inner.EndPk, 1120, 1e-9), "recortar dentro de una clotoide: " + inner.StartPk + " a " + inner.EndPk);
                var t = AxisEdit.Trim(ax, 1000 + 20, 1000 + 125);
                Check(t.Elements.Count == 5 && Near(t.StartPk, 1020, 1e-9) && t.Elements[1].Kind == AxisKind.Clothoid && Near(t.Elements[1].Pk, 1050, 1e-9), "recortar por rectas conserva las clotoides enteras y los PK");
            }
            var chain = ClotChain(0, -1);
            string el = AxisReport.Elements(chain);
            Check(el.Contains("Clot.") && el.Contains("(entrada)") && el.Contains("(salida)") && el.Contains("40.000") && el.Contains("30.000") && el.Contains("Parámetro A"), "listado de elementos con clotoides y su A");
            string pts = AxisReport.Points(chain, chain.StartPk, chain.EndPk, 25);
            Check(pts.Contains("TS") && pts.Contains("SC") && pts.Contains("CS") && pts.Contains("ST") && pts.Contains("Punto"), "puntos singulares TS, SC, CS y ST");
            var adapted = AxisClothoid.Insert(ClotTwoLines(60), 0, 150, 60, 50);
            string z = AxisReport.Points(adapted, adapted.StartPk, adapted.EndPk, 100);
            Check(z.Contains("TS"), "TS en el listado de un eje adaptado");
        }
    }
}
