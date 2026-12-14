using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 043: movimientos de tierras. Oráculos de el programa de referencia (Ejemplo12) en _pruebas\movtierras_043 (§59).
    static partial class Program
    {
        static string K043(string file) { return Pruebas25(Path.Combine("movtierras_043", file)); }

        /// <summary>Explanada1.dwg de Ejemplo12 (polilínea cerrada de 4 vértices).</summary>
        static List<XYZ> Explanada1()
        {
            return new List<XYZ>
            {
                new XYZ(376182.886901923, 4085647.550867, 0), new XYZ(376193.286260402, 4085511.75062504, 0),
                new XYZ(376370.075343356, 4085520.06492584, 0), new XYZ(376365.222306914, 4085653.0937342, 0)
            };
        }

        /// <summary>Explanada2.dwg de Ejemplo12 (polilínea cerrada de 4 vértices).</summary>
        static List<XYZ> Explanada2()
        {
            return new List<XYZ>
            {
                new XYZ(376214.834698907, 4085627.50622097, 0), new XYZ(376216.016287606, 4085542.48490007, 0),
                new XYZ(376347.566433142, 4085546.02745494, 0), new XYZ(376342.84008178, 4085632.62324398, 0)
            };
        }

        static double RoofFormula(EarthPolygon p, bool cut, double x, double y)
        {
            // cota = cota de la explanada ± mayor (distancia al lado / talud) entre los lados con el punto en su exterior
            double best = 0;
            for (int i = 0; i < p.N; i++)
            {
                double d = p.SignedDistance(i, x, y);
                if (d <= 0) continue;
                double t = d / (cut ? p.CutSlope[i] : p.FillSlope[i]);
                if (t > best) best = t;
            }
            return p.Z[0] + (cut ? best : -best);
        }

        /// <summary>T1.1 (RF-1): techo de taludes de cuatro aguas con inglete (poligonales convexas).</summary>
        static void TestSlopeRoofConvex()
        {
            var rnd = new Random(43);
            // Cuadrado 100 × 100 en antihorario y en horario: mismos resultados
            var sq = new List<XYZ> { new XYZ(0, 0, 0), new XYZ(100, 0, 0), new XYZ(100, 100, 0), new XYZ(0, 100, 0) };
            var sqCw = new List<XYZ>(sq); sqCw.Reverse();
            var pa = EarthPolygon.Create(sq, 100, SlopePair.Default, null);
            var pb = EarthPolygon.Create(sqCw, 100, SlopePair.Default, null);
            Check(!pa.Reversed && pb.Reversed && pa.IsConvex && pb.IsConvex && Math.Abs(pa.Area - 10000) < 1e-9, "cuadrado: orientación normalizada, convexo y área 10000");
            var box = new Bounds2 { MinX = -500, MinY = -500, MaxX = 600, MaxY = 600 };
            foreach (bool cut in new[] { true, false })
            {
                var ra = SlopeRoof.Build(pa, cut, box); var rb = SlopeRoof.Build(pb, cut, box);
                Check(ra.Facets.Count == 4 && rb.Facets.Count == 4, "un cuadrado da 4 facetas (" + (cut ? "desmonte" : "terraplén") + ")");
                int tested = 0;
                for (int k = 0; k < 400; k++)
                {
                    double x = rnd.NextDouble() * 1000 - 450, y = rnd.NextDouble() * 1000 - 450;
                    if (pa.Contains(x, y)) continue;
                    double za, zb;
                    bool oka = ra.TryGetZ(x, y, out za), okb = rb.TryGetZ(x, y, out zb);
                    Check(oka && okb, "el techo cubre el punto exterior");
                    double f = RoofFormula(pa, cut, x, y);
                    Check(Math.Abs(za - f) < 1e-7 && Math.Abs(zb - f) < 1e-7, "cuadrado: techo = fórmula de la spec en (" + x.ToString("0.0", CultureInfo.InvariantCulture) + "," + y.ToString("0.0", CultureInfo.InvariantCulture) + "): " + za + " / " + zb + " / " + f);
                    tested++;
                }
                Check(tested > 300, "se probaron muchos puntos exteriores");
                double zin;
                Check(!ra.TryGetZ(50, 50, out zin), "dentro de la poligonal no hay techo");
            }
            // Explanada1 de Ejemplo12 (rectángulo girado, no ortogonal) con la fórmula de la spec
            var e1 = EarthPolygon.Create(Explanada1(), 579.428, SlopePair.Default, null);
            var bb = new Bounds2 { MinX = 376000, MinY = 4085400, MaxX = 376600, MaxY = 4085800 };
            foreach (bool cut in new[] { true, false })
            {
                var roof = SlopeRoof.Build(e1, cut, bb);
                for (int k = 0; k < 300; k++)
                {
                    double x = bb.MinX + rnd.NextDouble() * 600, y = bb.MinY + rnd.NextDouble() * 400;
                    if (e1.Contains(x, y)) continue;
                    double z;
                    Check(roof.TryGetZ(x, y, out z) && Math.Abs(z - RoofFormula(e1, cut, x, y)) < 1e-6, "Explanada1: techo = fórmula");
                }
            }
            // Los 79 contactos de Terreno2.SUP (generado por el programa de referencia): sobre el techo (en distancia horizontal; el programa de referencia cae a < 1 mm)
            var orig = (Tin)SurfaceIO.Load(K043("Terreno.SUP")); var t2 = (Tin)SurfaceIO.Load(K043("Terreno2.SUP"));
            var key = new HashSet<string>();
            for (int v = 0; v < orig.VertexCount; v++) key.Add(orig.X[v].ToString("0.000", CultureInfo.InvariantCulture) + "," + orig.Y[v].ToString("0.000", CultureInfo.InvariantCulture));
            var cutRoof = SlopeRoof.Build(e1, true, bb); var fillRoof = SlopeRoof.Build(e1, false, bb);
            int contacts = 0; double worst = 0;
            for (int v = 0; v < t2.VertexCount; v++)
            {
                if (key.Contains(t2.X[v].ToString("0.000", CultureInfo.InvariantCulture) + "," + t2.Y[v].ToString("0.000", CultureInfo.InvariantCulture))) continue;
                if (Math.Abs(t2.Z[v] - 579.428) < 0.0006) continue;
                bool isCut = t2.Z[v] > 579.428;
                double zr;
                Check((isCut ? cutRoof : fillRoof).TryGetZ(t2.X[v], t2.Y[v], out zr), "el contacto cae sobre el techo");
                double err = Math.Abs(zr - t2.Z[v]) * (isCut ? 0.667 : 1.5);       // error en distancia horizontal
                worst = Math.Max(worst, err);
                Check(err <= 0.001, "contacto de el programa de referencia fuera del techo: " + err.ToString("0.000", CultureInfo.InvariantCulture));
                contacts++;
            }
            Check(contacts == 79, "los 79 contactos de el programa de referencia (hay " + contacts + ")");
            Console.WriteLine("       contactos de Terreno2.SUP sobre el techo: {0}, error máximo {1:0.0000} m", contacts, worst);
            // Taludes distintos por lado: envolvente de planos (lado 0 = sur con desmonte 0,5)
            var per = new List<SlopePair> { new SlopePair(0.5, 1.0), null, null, null };
            var ps = EarthPolygon.Create(sq, 100, SlopePair.Default, per);
            var rs = SlopeRoof.Build(ps, true, box);
            double zs;
            Check(rs.TryGetZ(50, -20, out zs) && Math.Abs(zs - (100 + 20 / 0.5)) < 1e-9, "lado con su propio talud: 20 m al sur a 0,5 = +40");
            Check(rs.TryGetZ(120, 50, out zs) && Math.Abs(zs - (100 + 20 / 0.667)) < 1e-9, "el resto usa el general");
            // el lado de entrada se conserva al invertir el orden
            var psCw = EarthPolygon.Create(sqCw, 100, SlopePair.Default, new List<SlopePair> { null, null, null, new SlopePair(0.5, 1.0) });
            Check(Math.Abs(psCw.CutSlope.Min() - 0.5) < 1e-12 && psCw.CutSlope[psCw.InputEdge.ToList().IndexOf(3)] == 0.5, "el lado de la entrada horaria se corresponde");
            // validación
            string m1 = null, m2 = null, m3 = null;
            try { EarthPolygon.Create(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(1, 0, 0) }, 0, null, null); } catch (SurfaceException e) { m1 = e.Message; }
            try { EarthPolygon.Create(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(10, 10, 0), new XYZ(10, 0, 0), new XYZ(0, 10, 0) }, 0, null, null); } catch (SurfaceException e) { m2 = e.Message; }
            try { EarthPolygon.Create(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(0, 0, 0), new XYZ(10, 0, 0), new XYZ(0, 10, 0) }, 0, null, null); } catch (SurfaceException e) { m3 = e.Message; }
            Check(m1 != null && m1.Contains("3 vértices") && m2 != null && m2.Contains("cruza") && m3 != null && m3.Contains("repetidos"), "validación: pocos vértices, autointersección y repetidos");
            var closed = new List<XYZ>(sq); closed.Add(sq[0]);
            Check(EarthPolygon.Create(closed, 0, null, null).N == 4, "el vértice de cierre repetido se descarta");
        }

        /// <summary>T1.2 (RF-1): taludes por lado, cota por vértice y poligonales cóncavas.</summary>
        static void TestSlopeRoofGeneral()
        {
            var rnd = new Random(44);
            // Con taludes iguales el resultado coincide con el de un lado único (envolvente de planos)
            var sq = new List<XYZ> { new XYZ(0, 0, 0), new XYZ(100, 0, 0), new XYZ(100, 100, 0), new XYZ(0, 100, 0) };
            var box = new Bounds2 { MinX = -500, MinY = -500, MaxX = 600, MaxY = 600 };
            // Cota por vértice: la faceta de cada lado pasa por la recta 3D del lado
            var sqz = new List<XYZ> { new XYZ(0, 0, 10), new XYZ(100, 0, 20), new XYZ(100, 100, 20), new XYZ(0, 100, 10) };
            var pz = EarthPolygon.CreateWithZ(sqz, SlopePair.Default, null);
            var rz = SlopeRoof.Build(pz, true, box);
            double z;
            Check(rz.TryGetZ(50, -10, out z) && Math.Abs(z - (15 + 10 / 0.667)) < 1e-9, "cota por vértice: el lado sur pasa de 10 a 20 y el punto a 50 m queda en 15 + d/talud");
            // L cóncava: techo continuo y cubre el exterior
            var L = new List<XYZ>
            {
                new XYZ(0, 0, 0), new XYZ(60, 0, 0), new XYZ(60, 20, 0), new XYZ(20, 20, 0), new XYZ(20, 60, 0), new XYZ(0, 60, 0)
            };
            var pl = EarthPolygon.Create(L, 50, SlopePair.Default, null);
            Check(!pl.IsConvex && pl.ConvexVertex.Count(c => !c) == 1, "la L tiene un vértice cóncavo");
            foreach (bool cut in new[] { true, false })
            {
                var roof = SlopeRoof.Build(pl, cut, box);
                int covered = 0, total = 0;
                for (int k = 0; k < 600; k++)
                {
                    double x = rnd.NextDouble() * 400 - 150, y = rnd.NextDouble() * 400 - 150;
                    if (pl.Contains(x, y)) continue;
                    total++;
                    double zr;
                    if (roof.TryGetZ(x, y, out zr))
                    {
                        covered++;
                        // el frente con inglete llega antes que el redondo: la distancia del frente no supera la distancia real a la poligonal
                        double dmin = double.MaxValue;
                        for (int i = 0; i < pl.N; i++) dmin = Math.Min(dmin, DistSeg(pl, i, x, y));
                        double t = Math.Abs(zr - 50) * (cut ? 0.667 : 1.5);
                        Check(t <= dmin + 1e-6 && t > 0.7 * dmin - 1e-6, "la distancia del frente (" + t.ToString("0.00", CultureInfo.InvariantCulture) + ") no supera la distancia real (" + dmin.ToString("0.00", CultureInfo.InvariantCulture) + ")");
                    }
                }
                Check(covered == total && total > 400, "el techo de la L cubre todo el exterior (" + covered + "/" + total + ")");
                // continuidad: puntos vecinos tienen cotas próximas
                for (int k = 0; k < 300; k++)
                {
                    double x = rnd.NextDouble() * 300 - 100, y = rnd.NextDouble() * 300 - 100;
                    if (pl.Contains(x, y) || pl.Contains(x + 0.01, y)) continue;
                    double z1, z2;
                    if (roof.TryGetZ(x, y, out z1) && roof.TryGetZ(x + 0.01, y, out z2))
                        Check(Math.Abs(z1 - z2) <= 0.01 * 1.5 + 1e-9, "techo continuo");
                }
            }
            // la esquina entrante: los lados contiguos de la L se encuentran en una línea de valle
            var rc = SlopeRoof.Build(pl, true, box);
            double zc;
            Check(rc.TryGetZ(30, 30, out zc), "punto en la esquina entrante cubierto");
            // en la diagonal del hueco (30,30) la distancia a los dos lados vale 10 → cota 50 + 10/0,667
            Check(Math.Abs(zc - (50 + 10 / 0.667)) < 1e-9, "valle de la esquina entrante a la distancia de los dos lados");
            // T y U: sin huecos de cobertura
            var U = new List<XYZ>
            {
                new XYZ(0, 0, 0), new XYZ(90, 0, 0), new XYZ(90, 80, 0), new XYZ(60, 80, 0), new XYZ(60, 30, 0), new XYZ(30, 30, 0), new XYZ(30, 80, 0), new XYZ(0, 80, 0)
            };
            var pu = EarthPolygon.Create(U, 10, SlopePair.Default, null);
            foreach (bool cut in new[] { true, false })
            {
                var roof = SlopeRoof.Build(pu, cut, box);
                int bad = 0, total = 0;
                for (int k = 0; k < 800; k++)
                {
                    double x = rnd.NextDouble() * 300 - 100, y = rnd.NextDouble() * 300 - 100;
                    if (pu.Contains(x, y)) continue;
                    total++;
                    double zr;
                    if (!roof.TryGetZ(x, y, out zr)) bad++;
                }
                Check(bad == 0, "U: el techo cubre todo el exterior (" + bad + " huecos de " + total + ")");
            }
        }

        /// <summary>TIN regular sintético: rejilla de nx × ny celdas de lado <paramref name="step"/> con dos triángulos por celda.</summary>
        static Tin GridTin(double x0, double y0, int nx, int ny, double step, Func<double, double, double> z)
        {
            int w = nx + 1;
            var xs = new double[w * (ny + 1)]; var ys = new double[xs.Length]; var zs = new double[xs.Length];
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++) { int k = j * w + i; xs[k] = x0 + i * step; ys[k] = y0 + j * step; zs[k] = z(xs[k], ys[k]); }
            var t = new List<int>();
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
                    if ((i + j) % 2 == 0) { t.AddRange(new[] { a, b, d, a, d, c }); } else { t.AddRange(new[] { a, b, c, b, d, c }); }
                }
            return new Tin(xs, ys, zs, t.ToArray());
        }

        static double RingArea(List<XYZ> r)
        {
            double a = 0;
            for (int i = 0; i < r.Count; i++) { var p = r[i]; var q = r[(i + 1) % r.Count]; a += p.X * q.Y - q.X * p.Y; }
            return a / 2;
        }

        /// <summary>Propiedades que debe cumplir cualquier contacto: sobre aristas del TIN, a la cota del terreno y del techo.</summary>
        static void CheckContactProperties(Tin tin, EarthContact ct, string what)
        {
            int n = 0;
            var all = new List<XYZ>();
            foreach (var r in ct.Rings) all.AddRange(r);
            foreach (var r in ct.OpenLines) all.AddRange(r);
            foreach (var p in all)
            {
                double zt;
                Check(tin.TryGetZ(p.X, p.Y, out zt) && Math.Abs(zt - p.Z) < 1e-6, what + ": el contacto está a la cota del terreno");
                double zr = double.NaN; bool ok = false;
                if (ct.CutRoof != null && ct.CutRoof.TryGetZ(p.X, p.Y, out zr) && Math.Abs(zr - p.Z) < 1e-6) ok = true;
                if (!ok && ct.FillRoof != null && ct.FillRoof.TryGetZ(p.X, p.Y, out zr) && Math.Abs(zr - p.Z) < 1e-6) ok = true;
                Check(ok, what + ": el contacto está sobre el techo de taludes (" + p + " techo " + zr + ")");
                bool onEdge = EarthContact.OnTinEdge(tin, p.X, p.Y);
                bool isInfl = ct.Inflexion.Any(q => Math.Abs(q.X - p.X) < 1e-3 && Math.Abs(q.Y - p.Y) < 1e-3);
                Check(onEdge != isInfl, what + ": o está sobre una arista del TIN o es un punto de inflexión");
                n++;
            }
            Check(n > 0, what + ": hay contacto");
        }

        /// <summary>T2.1 (RF-2): contacto por cota de explanada.</summary>
        static void TestEarthContactExplanada()
        {
            // Terreno llano a 100 m y explanada cuadrada de 100 m a 105 (terraplén): contacto = cuadrado ensanchado 5 × 1,5 = 7,5 m con inglete
            var flat = GridTin(-200, -200, 20, 20, 20, (x, y) => 100);
            var sq = new List<XYZ> { new XYZ(3, 7, 0), new XYZ(103, 7, 0), new XYZ(103, 107, 0), new XYZ(3, 107, 0) };    // desplazado: las esquinas no caen sobre aristas de la rejilla
            var fill = EarthContact.ByExplanada(flat, EarthPolygon.Create(sq, 105, SlopePair.Default, null), true, true);
            Check(fill.Rings.Count == 1 && fill.OpenLines.Count == 0 && fill.CutSegments == 0 && fill.FillSegments > 0, "terraplén sobre terreno llano: un anillo y solo segmentos de terraplén");
            Check(Math.Abs(RingArea(fill.Rings[0]) - 115 * 115) < 1e-6 && fill.Rings[0].All(p => Math.Abs(p.Z - 100) < 1e-9), "el contacto es un cuadrado de 115 m a la cota 100");
            CheckContactProperties(flat, fill, "terraplén llano");
            Check(fill.Inflexion.Count == 4 && fill.Explanada.Count >= 4, "cuatro esquinas de inflexión y la explanada con sus vértices");
            Check(fill.Explanada.All(p => Math.Abs(p.Z - 105) < 1e-12), "la explanada está a su cota");
            // desmonte: 5 m por debajo → talud 0,667 → ensanche 3,335
            var cut = EarthContact.ByExplanada(flat, EarthPolygon.Create(sq, 95, SlopePair.Default, null), true, true);
            Check(cut.Rings.Count == 1 && cut.FillSegments == 0 && Math.Abs(RingArea(cut.Rings[0]) - Math.Pow(100 + 2 * 5 * 0.667, 2)) < 1e-6, "desmonte sobre terreno llano: cuadrado de 106,67 m");
            CheckContactProperties(flat, cut, "desmonte llano");
            // ladera: z = 100 + 0,1·x, explanada a 105: desmonte a un lado, terraplén al otro
            var hill = GridTin(-300, -300, 30, 30, 20, (x, y) => 100 + 0.1 * x);
            var ex = EarthPolygon.Create(sq, 105, SlopePair.Default, null);
            var ct = EarthContact.ByExplanada(hill, ex, true, true);
            Check(ct.Rings.Count == 1 && ct.OpenLines.Count == 0 && ct.CutSegments > 0 && ct.FillSegments > 0, "ladera: un anillo con desmonte y terraplén");
            CheckContactProperties(hill, ct, "ladera");
            Check(ct.Rings[0].Count >= 8, "el contacto de la ladera tiene varios vértices (" + ct.Rings[0].Count + ")");
            // explanada fuera de la superficie: error claro
            string msg = null;
            try { EarthContact.ByExplanada(flat, EarthPolygon.Create(new List<XYZ> { new XYZ(5000, 5000, 0), new XYZ(5100, 5000, 0), new XYZ(5100, 5100, 0) }, 100, SlopePair.Default, null), true, true); }
            catch (SurfaceException e) { msg = e.Message; }
            Check(msg != null && msg.Contains("La explanada debe intersectar con la cota"), "explanada fuera de la superficie: error");
            // Oráculo de el programa de referencia (Ejemplo12): Terreno.SUP + Explanada1 a 579,428 → los 79 contactos de Terreno2.SUP
            var orig = (Tin)SurfaceIO.Load(K043("Terreno.SUP")); var t2 = (Tin)SurfaceIO.Load(K043("Terreno2.SUP"));
            var e1 = EarthPolygon.Create(Explanada1(), 579.428, SlopePair.Default, null);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var c1 = EarthContact.ByExplanada(orig, e1, true, true);
            long ms = sw.ElapsedMilliseconds;
            CheckContactProperties(orig, c1, "Ejemplo12");
            var key = new HashSet<string>();
            for (int v = 0; v < orig.VertexCount; v++) key.Add(orig.X[v].ToString("0.000", CultureInfo.InvariantCulture) + "," + orig.Y[v].ToString("0.000", CultureInfo.InvariantCulture));
            var tc = new List<XYZ>();
            for (int v = 0; v < t2.VertexCount; v++)
            {
                if (key.Contains(t2.X[v].ToString("0.000", CultureInfo.InvariantCulture) + "," + t2.Y[v].ToString("0.000", CultureInfo.InvariantCulture))) continue;
                if (Math.Abs(t2.Z[v] - 579.428) < 0.0006) continue;
                tc.Add(new XYZ(t2.X[v], t2.Y[v], t2.Z[v]));
            }
            Check(c1.Rings.Count == 1 && c1.OpenLines.Count == 0, "Ejemplo12: un solo anillo cerrado (" + c1.Rings.Count + " anillos, " + c1.OpenLines.Count + " abiertos)");
            var mine = c1.Rings[0].Where(p => Math.Abs(p.Z - 579.428) > 0.0006).ToList();
            Check(Math.Abs(mine.Count - tc.Count) <= 3, "vértices de contacto: " + mine.Count + " frente a los " + tc.Count + " de el programa de referencia (± 3)");
            double worst = 0; int unmatched = 0;
            foreach (var q in tc)
            {
                double dmin = mine.Min(p => Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y)));
                worst = Math.Max(worst, dmin);
                if (dmin > 0.01) unmatched++;
            }
            Console.WriteLine("       contacto Ejemplo12: {0} vértices propios, {1} de el programa de referencia, {2} sin pareja a 1 cm, distancia máxima {3:0.0000} m, {4} ms", mine.Count, tc.Count, unmatched, worst, ms);
            Check(unmatched <= 3, "los vértices de contacto de el programa de referencia coinciden con los propios a 1 cm (" + unmatched + " sin pareja)");
        }

        /// <summary>T2.2 (RF-3): contacto por cota de terreno (los taludes bajan o suben hacia dentro hasta la cota).</summary>
        static void TestEarthContactTerreno()
        {
            var flat = GridTin(-200, -200, 20, 20, 20, (x, y) => 100);
            var sq = new List<XYZ> { new XYZ(3, 7, 0), new XYZ(103, 7, 0), new XYZ(103, 107, 0), new XYZ(3, 107, 0) };
            // desmonte: terreno a 100 y explanada a 95 → la explanada es el cuadrado menos 5 × 0,667 por lado
            var cut = EarthContact.ByTerreno(flat, sq, 95, SlopePair.Default, null);
            Check(cut.ExplanadaRings.Count == 1 && cut.Explanada.All(p => Math.Abs(p.Z - 95) < 1e-12), "desmonte: una explanada a su cota");
            Check(Math.Abs(RingArea(cut.Explanada) - Math.Pow(100 - 2 * 5 * 0.667, 2)) < 1e-6, "desmonte: explanada de 93,33 m de lado (" + RingArea(cut.Explanada) + ")");
            Check(cut.Rings.Count == 1 && cut.Rings[0].All(p => Math.Abs(p.Z - 100) < 1e-9) && Math.Abs(RingArea(cut.Rings[0]) - 10000) < 1e-6, "el contacto es la poligonal a la cota del terreno");
            Check(cut.CutRoof != null && cut.FillRoof == null, "solo se usa el talud de desmonte");
            Check(cut.Hips.Count == 4, "cuatro líneas de inglete (" + cut.Hips.Count + ")");
            foreach (var h in cut.Hips)
                Check(Math.Abs(h[0].Z - 100) < 1e-9 && Math.Abs(h[1].Z - 95) < 1e-9, "el inglete va del contacto (terreno) a la explanada");
            // terraplén: terreno a 100 y explanada a 105 → 5 × 1,5 por lado
            var fill = EarthContact.ByTerreno(flat, sq, 105, SlopePair.Default, null);
            Check(Math.Abs(RingArea(fill.Explanada) - Math.Pow(100 - 15, 2)) < 1e-6 && fill.FillRoof != null && fill.CutRoof == null, "terraplén: explanada de 85 m de lado");
            // taludes por lado: el lado sur (1.º) con desmonte 0,5
            var per = new List<SlopePair> { new SlopePair(0.5, 1.0), null, null, null };
            var cutPer = EarthContact.ByTerreno(flat, sq, 95, SlopePair.Default, per);
            double minY = cutPer.Explanada.Min(p => p.Y), maxY = cutPer.Explanada.Max(p => p.Y);
            Check(Math.Abs(minY - (7 + 2.5)) < 1e-9 && Math.Abs(maxY - (107 - 3.335)) < 1e-9, "el lado con su propio talud retrocede 2,5 y el opuesto 3,335");
            // contacto con partes en desmonte y en terraplén: error
            var hill = GridTin(-300, -300, 30, 30, 20, (x, y) => 100 + 0.1 * x);
            string msg = null;
            try { EarthContact.ByTerreno(hill, sq, 105, SlopePair.Default, null); } catch (SurfaceException e) { msg = e.Message; }
            Check(msg != null && msg.Contains("Explanada errónea"), "contacto mixto: «Explanada errónea»");
            // vértice fuera de la superficie
            string msg2 = null;
            try { EarthContact.ByTerreno(flat, new List<XYZ> { new XYZ(5000, 5000, 0), new XYZ(5100, 5000, 0), new XYZ(5100, 5100, 0) }, 95, SlopePair.Default, null); } catch (SurfaceException e) { msg2 = e.Message; }
            Check(msg2 != null && msg2.Contains("fuera de la superficie"), "vértices fuera de la superficie");
            // terreno plano inclinado: los cruces con el TIN no cambian el talud (4 lados) pero el contacto los lleva
            var slope = GridTin(-300, -300, 30, 30, 20, (x, y) => 100 + 0.1 * x);
            var planar = EarthContact.ByTerreno(slope, sq, 90, SlopePair.Default, null);
            Check(planar.Poly.N == 4 && planar.Rings[0].Count > 4 && planar.Rings[0].All(p => Math.Abs(p.Z - (100 + 0.1 * p.X)) < 1e-9), "terreno plano: el talud se calcula con 4 lados y el contacto lleva los cruces con el TIN (" + planar.Rings[0].Count + ")");
            // terreno curvo: los lados toman la cota del terreno en cada cruce con una arista del TIN
            var bump = GridTin(-300, -300, 30, 30, 20, (x, y) => 100 + 0.002 * (x * x + y * y));
            var curved = EarthContact.ByTerreno(bump, sq, 90, SlopePair.Default, null);
            double zz;
            Check(curved.Rings[0].Count > 8 && curved.Rings[0].All(p => bump.TryGetZ(p.X, p.Y, out zz) && Math.Abs(p.Z - zz) < 1e-9), "terreno curvo: cruces con aristas del TIN a la cota del terreno (" + curved.Rings[0].Count + " vértices)");
            Check(curved.Explanada.All(p => Math.Abs(p.Z - 90) < 1e-12) && curved.ExplanadaRings.Count == 1, "la explanada de la ladera está a su cota");

            // Oráculo de el programa de referencia (Ejemplo12): Terreno2.SUP (explanada a 579,428) + Explanada2 a 575 → Terreno3.SUP
            var t2 = (Tin)SurfaceIO.Load(K043("Terreno2.SUP")); var t3 = (Tin)SurfaceIO.Load(K043("Terreno3.SUP"));
            var ex2 = Explanada2();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var ct = EarthContact.ByTerreno(t2, ex2, 575, SlopePair.Default, null);
            long ms = sw.ElapsedMilliseconds;
            Check(ct.Rings.Count == 1 && ct.ExplanadaRings.Count == 1 && ct.OpenLines.Count == 0, "Ejemplo12: un contacto y una explanada");
            var key = new HashSet<string>();
            for (int v = 0; v < t2.VertexCount; v++) key.Add(t2.X[v].ToString("0.000", CultureInfo.InvariantCulture) + "," + t2.Y[v].ToString("0.000", CultureInfo.InvariantCulture));
            var tcExp = new List<XYZ>(); var tcOther = new List<XYZ>();
            for (int v = 0; v < t3.VertexCount; v++)
            {
                if (key.Contains(t3.X[v].ToString("0.000", CultureInfo.InvariantCulture) + "," + t3.Y[v].ToString("0.000", CultureInfo.InvariantCulture))) continue;
                (Math.Abs(t3.Z[v] - 575) < 0.0006 ? tcExp : tcOther).Add(new XYZ(t3.X[v], t3.Y[v], t3.Z[v]));
            }
            double worst = 0; int unmatched = 0;
            foreach (var q in tcExp)
            {
                // los cruces con aristas del TIN pueden caer en sitios distintos: se compara con la polilínea de la explanada, no con sus vértices
                double dmin = double.MaxValue;
                for (int i = 0; i < ct.Explanada.Count; i++)
                {
                    var a = ct.Explanada[i]; var b = ct.Explanada[(i + 1) % ct.Explanada.Count];
                    double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
                    double s = l2 > 0 ? Math.Max(0, Math.Min(1, ((q.X - a.X) * dx + (q.Y - a.Y) * dy) / l2)) : 0;
                    double qx = a.X + s * dx, qy = a.Y + s * dy;
                    dmin = Math.Min(dmin, Math.Sqrt((q.X - qx) * (q.X - qx) + (q.Y - qy) * (q.Y - qy)));
                }
                worst = Math.Max(worst, dmin);
                if (dmin > 0.01) unmatched++;
            }
            Console.WriteLine("       explanada Ejemplo12: {0} vértices propios, {1} de el programa de referencia a 575, {2} fuera de mi polilínea a 1 cm, distancia máxima {3:0.0000} m; contacto: {4} vértices propios, {5} otros nuevos en el programa de referencia; {6} ms",
                ct.Explanada.Count, tcExp.Count, unmatched, worst, ct.Rings[0].Count, tcOther.Count, ms);
            Check(unmatched == 0, "los vértices de la explanada de el programa de referencia caen sobre la explanada propia a 1 cm (" + unmatched + " fuera, máxima " + worst.ToString("0.0000", CultureInfo.InvariantCulture) + " m)");
        }

        /// <summary>T2.3 (RF-4): variantes solo desmonte y solo terraplén.</summary>
        static void TestEarthContactVariants()
        {
            var hill = GridTin(-300, -300, 30, 30, 20, (x, y) => 100 + 0.1 * x);
            var sq = new List<XYZ> { new XYZ(3, 7, 0), new XYZ(103, 7, 0), new XYZ(103, 107, 0), new XYZ(3, 107, 0) };
            var poly = EarthPolygon.Create(sq, 105, SlopePair.Default, null);
            var both = EarthContact.ByExplanada(hill, poly, EarthMode.Both);
            var cut = EarthContact.ByExplanada(hill, poly, EarthMode.CutOnly);
            var fill = EarthContact.ByExplanada(hill, poly, EarthMode.FillOnly);
            Check(cut.CutSegments > 0 && cut.FillSegments == 0 && cut.FillRoof == null, "solo desmonte: solo segmentos de desmonte");
            Check(fill.FillSegments > 0 && fill.CutSegments == 0 && fill.CutRoof == null, "solo terraplén: solo segmentos de terraplén");
            Check(cut.Rings.Count == 0 && cut.OpenLines.Count == 1 && fill.Rings.Count == 0 && fill.OpenLines.Count == 1, "cada variante da un tramo abierto que acaba en la explanada");
            Check(cut.Warnings.Count == 0 && fill.Warnings.Count == 0, "los tramos que acaban en la explanada no se avisan como salida de la superficie");
            Check(both.Rings.Count == 1 && both.CutSegments == cut.CutSegments && both.FillSegments == fill.FillSegments, "desmonte + terraplén = el contacto completo");
            // los vértices de las variantes están en el anillo completo
            foreach (var line in new[] { cut.OpenLines[0], fill.OpenLines[0] })
                foreach (var p in line)
                    Check(both.Rings[0].Any(q => Math.Abs(q.X - p.X) < 1e-4 && Math.Abs(q.Y - p.Y) < 1e-4), "los vértices de la variante son del contacto completo");
            Check(cut.OpenLines[0].Count + fill.OpenLines[0].Count - 2== both.Rings[0].Count, "los dos tramos suman el anillo (compartiendo los dos extremos)");
            // explanada toda en desmonte (terreno llano a 100 y cota 95): la variante de terraplén no corta
            var flat = GridTin(-200, -200, 20, 20, 20, (x, y) => 100);
            var low = EarthPolygon.Create(sq, 95, SlopePair.Default, null);
            string msg = null;
            try { EarthContact.ByExplanada(flat, low, EarthMode.FillOnly); } catch (SurfaceException e) { msg = e.Message; }
            Check(msg != null && msg.Contains("La explanada debe intersectar con la cota"), "solo terraplén con la explanada en desmonte: error");
            Check(EarthContact.ByExplanada(flat, low, EarthMode.CutOnly).Rings.Count == 1, "solo desmonte con la explanada en desmonte: igual que ambos");
            // por cota de terreno: el signo del terreno bajo el contacto debe cuadrar con la variante
            string m1 = null, m2 = null;
            try { EarthContact.ByTerreno(flat, sq, 95, SlopePair.Default, null, EarthMode.FillOnly); } catch (SurfaceException e) { m1 = e.Message; }
            try { EarthContact.ByTerreno(flat, sq, 105, SlopePair.Default, null, EarthMode.CutOnly); } catch (SurfaceException e) { m2 = e.Message; }
            Check(m1 != null && m1.Contains("Explanada errónea") && m2 != null && m2.Contains("Explanada errónea"), "por cota de terreno: la variante debe cuadrar con el terreno");
            Check(EarthContact.ByTerreno(flat, sq, 95, SlopePair.Default, null, EarthMode.CutOnly).CutRoof != null && EarthContact.ByTerreno(flat, sq, 105, SlopePair.Default, null, EarthMode.FillOnly).FillRoof != null, "por cota de terreno: Cabeza de Desmonte y Pie de Terraplén");
        }

        /// <summary>Cota esperada de la superficie nueva: la explanada dentro de la poligonal; fuera, el terreno recortado por los techos de desmonte y de terraplén.</summary>
        static double ExpectedZ(Tin terrain, EarthContact ct, double x, double y, double cota)
        {
            double zt;
            if (!terrain.TryGetZ(x, y, out zt)) return double.NaN;
            if (ct.Poly.Contains(x, y)) return cota;
            double zc, zf;
            if (ct.CutRoof != null && ct.CutRoof.TryGetZ(x, y, out zc) && zt > zc) return zc;
            if (ct.FillRoof != null && ct.FillRoof.TryGetZ(x, y, out zf) && zt < zf) return zf;
            return zt;
        }

        /// <summary>Compara la superficie nueva con la cota esperada en puntos al azar y comprueba que el exterior no cambia.</summary>
        static void CheckEarthSurface(TriMesh orig, EarthSurfaceResult r, EarthContact ct, double cota, Bounds2 area, string what)
        {
            var tin = orig.ToTin();
            var rnd = new Random(31);
            int n = 0; double worst = 0;
            for (int k = 0; k < 4000; k++)
            {
                double x = area.MinX + rnd.NextDouble() * area.Width, y = area.MinY + rnd.NextDouble() * area.Height;
                double e = ExpectedZ(tin, ct, x, y, cota), z;
                if (double.IsNaN(e) || !r.Mesh.TryGetZ(x, y, out z)) continue;
                worst = Math.Max(worst, Math.Abs(z - e));
                n++;
            }
            Check(n > 1000 && worst < 1e-6, what + ": la cota de la superficie nueva coincide con la esperada en " + n + " puntos (error máximo " + worst.ToString("0.000000", CultureInfo.InvariantCulture) + ")");
            // exterior sin cambios: cada vértice del terreno fuera del contacto sigue con su cota
            var idx = new Dictionary<string, double>();
            for (int v = 0; v < r.Mesh.VertexCount; v++) idx[Math.Round(r.Mesh.X[v] * 1e6) + "," + Math.Round(r.Mesh.Y[v] * 1e6)] = r.Mesh.Z[v];
            int outside = 0, kept = 0;
            for (int v = 0; v < orig.VertexCount; v++)
            {
                if (EarthSurfaceInside(r.Contact, orig.X[v], orig.Y[v])) continue;
                outside++;
                double zz;
                if (idx.TryGetValue(Math.Round(orig.X[v] * 1e6) + "," + Math.Round(orig.Y[v] * 1e6), out zz) && Math.Abs(zz - orig.Z[v]) < 1e-9) kept++;
            }
            Check(outside > 0 && kept == outside, what + ": los " + outside + " vértices del exterior se conservan con su cota (" + kept + ")");
            // y los triángulos que no tocan el contacto
            var set = new HashSet<string>();
            for (int t = 0; t < r.Mesh.TriangleCount; t++) set.Add(TriKey(r.Mesh, t));
            int fullyOut = 0, same = 0;
            for (int t = 0; t < orig.TriangleCount; t++)
            {
                bool allOut = true;
                for (int i = 0; i < 3 && allOut; i++) { int a = orig.V[3 * t + i]; if (EarthSurfaceInside(r.Contact, orig.X[a], orig.Y[a])) allOut = false; }
                if (!allOut) continue;
                fullyOut++;
                if (set.Contains(TriKey(orig, t))) same++;
            }
            Check(fullyOut > 0 && same >= 0.95 * fullyOut, what + ": se conservan " + same + " de " + fullyOut + " triángulos del exterior");
        }

        static bool EarthSurfaceInside(IList<XYZ> poly, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].Y > y) != (poly[j].Y > y) && x < (poly[j].X - poly[i].X) * (y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X) inside = !inside;
            return inside;
        }

        static string TriKey(TriMesh m, int t)
        {
            var k = new[] { m.V[3 * t], m.V[3 * t + 1], m.V[3 * t + 2] }.Select(v => Math.Round(m.X[v] * 1e5) + "," + Math.Round(m.Y[v] * 1e5)).OrderBy(s => s, StringComparer.Ordinal);
            return string.Join("|", k);
        }

        /// <summary>T3.1 (RF-5): superficie nueva por edición local del TIN.</summary>
        static void TestEarthSurface()
        {
            var sq = new List<XYZ> { new XYZ(3, 7, 0), new XYZ(103, 7, 0), new XYZ(103, 107, 0), new XYZ(3, 107, 0) };
            var area = new Bounds2 { MinX = -150, MinY = -150, MaxX = 250, MaxY = 250 };
            // terraplén sobre terreno llano
            var flat = GridTin(-200, -200, 20, 20, 20, (x, y) => 100);
            var mFlat = TriMesh.FromTin(flat);
            var ctF = EarthContact.ByExplanada(flat, EarthPolygon.Create(sq, 105, SlopePair.Default, null), EarthMode.Both);
            var rF = EarthSurface.Build(mFlat, ctF, null);
            Check(rF.Mesh.Validate(false).Count == 0 && rF.Warnings.Count == 0, "terraplén llano: superficie válida y sin avisos");
            CheckEarthSurface(mFlat, rF, ctF, 105, area, "terraplén llano");
            Check(rF.Mesh.FlaggedEdgeCount > 0 && rF.Mesh.Layers.Any(l => l.Name == "SUP-EXPLANADA") && rF.Mesh.Layers.Any(l => l.Name == "SUP-CONTACTOS") && rF.Mesh.Layers.Any(l => l.Name == "SUP-INFLEXION"), "las capas SUP-EXPLANADA, SUP-CONTACTOS y SUP-INFLEXION existen");
            // desmonte sobre terreno llano
            var ctC = EarthContact.ByExplanada(flat, EarthPolygon.Create(sq, 95, SlopePair.Default, null), EarthMode.Both);
            var rC = EarthSurface.Build(mFlat, ctC, null);
            CheckEarthSurface(mFlat, rC, ctC, 95, area, "desmonte llano");
            // ladera: desmonte y terraplén a la vez
            var hill = GridTin(-300, -300, 30, 30, 20, (x, y) => 100 + 0.1 * x);
            var mHill = TriMesh.FromTin(hill);
            var ctH = EarthContact.ByExplanada(hill, EarthPolygon.Create(sq, 105, SlopePair.Default, null), EarthMode.Both);
            var rH = EarthSurface.Build(mHill, ctH, null);
            CheckEarthSurface(mHill, rH, ctH, 105, area, "ladera");
            // por cota de terreno
            var ctT = EarthContact.ByTerreno(flat, sq, 95, SlopePair.Default, null);
            var rT = EarthSurface.Build(mFlat, ctT, null);
            double z0;
            Check(rT.Mesh.TryGetZ(53, 57, out z0) && Math.Abs(z0 - 95) < 1e-9, "por cota de terreno: el centro de la explanada está a 95");
            Check(rT.Mesh.TryGetZ(-50, -50, out z0) && Math.Abs(z0 - 100) < 1e-9, "por cota de terreno: fuera del contacto el terreno no cambia");
            // se puede escribir y releer como .SUP
            string path = Path.Combine(Path.GetTempPath(), "tierras043_" + Guid.NewGuid().ToString("N") + ".SUP");
            try
            {
                SupWriter.Write(path, rH.Mesh, new SupWriteOptions { Name = "PRUEBA_TIERRAS", Overwrite = true });
                var back = (Tin)SurfaceIO.Load(path);
                double zb;
                Check(back.VertexCount == rH.Mesh.VertexCount && back.TriangleCount == rH.Mesh.TriangleCount && back.TryGetZ(53, 57, out zb) && Math.Abs(zb - 105) < 1e-9, "el .SUP se escribe y se relee con los mismos vértices y triángulos");
            }
            finally { try { File.Delete(path); } catch { } }
        }

        /// <summary>Máxima diferencia de cota entre dos superficies en puntos al azar de una caja; devuelve cuántos puntos se compararon.</summary>
        static int CompareSurfaces(ISurface a, ISurface b, Bounds2 box, int count, out double worst, out double mean)
        {
            var rnd = new Random(2043);
            int n = 0; worst = 0; mean = 0;
            for (int k = 0; k < count; k++)
            {
                double x = box.MinX + rnd.NextDouble() * box.Width, y = box.MinY + rnd.NextDouble() * box.Height, za, zb;
                if (!a.TryGetZ(x, y, out za) || !b.TryGetZ(x, y, out zb)) continue;
                double d = Math.Abs(za - zb);
                worst = Math.Max(worst, d); mean += d; n++;
            }
            if (n > 0) mean /= n;
            return n;
        }

        static VolumeResult Cube1m(ISurface a, ISurface b)
        {
            return VolumeEngine.Compute(a, b, new VolumeOptions { Method = VolumeMethod.Grid, CellSize = 1.0 });
        }

        /// <summary>T3.2 (RF-2, RF-3, RF-5): superficies nuevas frente a las generadas por el programa de referencia en Ejemplo12.</summary>
        static void TestEarthOracles()
        {
            // Oráculo 1: Terreno.SUP + Explanada1 a 579,428 (por cota de explanada) frente a Terreno2.SUP de el programa de referencia
            var sm = SupFile.ReadMesh(K043("Terreno.SUP"));
            var orig = sm.Mesh.ToTin();
            var t2 = (Tin)SurfaceIO.Load(K043("Terreno2.SUP"));
            var ex1 = EarthPolygon.Create(Explanada1(), 579.428, SlopePair.Default, null);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var ct1 = EarthContact.ByExplanada(orig, ex1, EarthMode.Both);
            var r1 = EarthSurface.Build(sm.Mesh, ct1, null);
            long ms = sw.ElapsedMilliseconds;
            Check(r1.Mesh.Validate(false).Count == 0, "Terreno2: la superficie nueva es válida");
            var mine1 = r1.Mesh.ToTin();
            var box = new Bounds2 { MinX = 376100, MinY = 4085450, MaxX = 376450, MaxY = 4085720 };
            double worst, mean;
            int n = CompareSurfaces(mine1, t2, box, 20000, out worst, out mean);
            var va = Cube1m(orig, mine1); var vb = Cube1m(orig, t2);
            double dv = Math.Max(Math.Abs(va.Cut - vb.Cut) / vb.Cut, Math.Abs(va.Fill - vb.Fill) / vb.Fill);
            Console.WriteLine("       Terreno2: {0} puntos, |dZ| máx {1:0.0000} m (media {2:0.00000}); desmonte {3:0.0} / {4:0.0}, terraplén {5:0.0} / {6:0.0} m³ (propios / el programa de referencia), dif. {7:0.000} %; {8} vértices propios, {9} de el programa de referencia; {10} ms",
                n, worst, mean, va.Cut, vb.Cut, va.Fill, vb.Fill, dv * 100, mine1.VertexCount, t2.VertexCount, ms);
            Check(n > 10000 && worst <= 0.05, "Terreno2: |ΔZ| ≤ 0,05 m frente a el programa de referencia en " + n + " puntos al azar (máximo " + worst.ToString("0.0000", CultureInfo.InvariantCulture) + ")");
            Check(dv <= 0.002, "Terreno2: volúmenes de desmonte y terraplén dentro del 0,2 % de los de el programa de referencia (" + (dv * 100).ToString("0.000", CultureInfo.InvariantCulture) + " %)");
            Check(Math.Abs(mine1.VertexCount - t2.VertexCount) <= 5, "Terreno2: número de vértices " + mine1.VertexCount + " frente a " + t2.VertexCount + " de el programa de referencia (± 5)");

            // Oráculo 2: Terreno2.SUP + Explanada2 a 575 (por cota de terreno) frente a Terreno3.SUP de el programa de referencia
            var sm2 = SupFile.ReadMesh(K043("Terreno2.SUP"));
            var t3 = (Tin)SurfaceIO.Load(K043("Terreno3.SUP"));
            var ct2 = EarthContact.ByTerreno(t2, Explanada2(), 575, SlopePair.Default, null);
            var r2 = EarthSurface.Build(sm2.Mesh, ct2, null);
            Check(r2.Mesh.Validate(false).Count == 0, "Terreno3: la superficie nueva es válida");
            var mine2 = r2.Mesh.ToTin();
            var box2 = new Bounds2 { MinX = 376180, MinY = 4085500, MaxX = 376390, MaxY = 4085660 };
            n = CompareSurfaces(mine2, t3, box2, 20000, out worst, out mean);
            va = Cube1m(t2, mine2); vb = Cube1m(t2, t3);
            dv = Math.Max(Math.Abs(va.Cut - vb.Cut) / Math.Max(1, vb.Cut), Math.Abs(va.Fill - vb.Fill) / Math.Max(1, vb.Fill));
            Console.WriteLine("       Terreno3: {0} puntos, |dZ| máx {1:0.0000} m (media {2:0.00000}); desmonte {3:0.0} / {4:0.0}, terraplén {5:0.0} / {6:0.0} m³ (propios / el programa de referencia); {7} vértices propios, {8} de el programa de referencia",
                n, worst, mean, va.Cut, vb.Cut, va.Fill, vb.Fill, mine2.VertexCount, t3.VertexCount);
            Check(n > 10000 && worst <= 0.05, "Terreno3: |ΔZ| ≤ 0,05 m frente a el programa de referencia en " + n + " puntos al azar (máximo " + worst.ToString("0.0000", CultureInfo.InvariantCulture) + ")");
            Check(Math.Abs(vb.Cut - va.Cut) <= 0.002 * vb.Cut && Math.Abs(vb.Fill - va.Fill) <= 0.002 * Math.Max(1, vb.Fill), "Terreno3: volúmenes dentro del 0,2 %");
            Check(Math.Abs(mine2.VertexCount - t3.VertexCount) <= 40, "Terreno3: número de vértices " + mine2.VertexCount + " frente a " + t3.VertexCount + " de el programa de referencia (± 40: el programa de referencia añade más vértices en cruces con aristas del TIN)");
        }

        /// <summary>T3.2 (RF-1, RF-2, RF-5): Terreno4.SUP de la guía (Ejemplo12): explanada a 557 con taludes distintos por lado.</summary>
        static void TestEarthTerreno4()
        {
            string dir = Path.Combine(Examples25Dir, "Ejemplo12", "Resultados");
            string f3 = Path.Combine(dir, "Terreno3.SUP"), f4 = Path.Combine(dir, "Terreno4.SUP");
            if (!File.Exists(f3) || !File.Exists(f4)) { Console.WriteLine("       (omitida: faltan Terreno3.SUP y Terreno4.SUP de la guía)"); return; }
            var sm = SupFile.ReadMesh(f3);
            var t3 = sm.Mesh.ToTin(); var t4 = (Tin)SurfaceIO.Load(f4);
            // Explanada3 de la guía: las esquinas de la explanada de Terreno4 (vértices a 557), de la esquina suroeste en sentido antihorario: sur, este, norte y oeste
            var poly = new List<XYZ> { new XYZ(376195.548, 4085130.743, 0), new XYZ(376374.969, 4085127.998, 0), new XYZ(376374.969, 4085264.328, 0), new XYZ(376192.802, 4085268.903, 0) };
            // Taludes de la guía: desmonte 0,667 N y S y 1,5 E y O; terraplén 1,5 N y S (por defecto) y 1,0 E y O
            var per = new List<SlopePair> { new SlopePair(0.667, 1.5), new SlopePair(1.5, 1.0), new SlopePair(0.667, 1.5), new SlopePair(1.5, 1.0) };
            var ct = EarthContact.ByExplanada(t3, EarthPolygon.Create(poly, 557, SlopePair.Default, per), EarthMode.Both);
            var r = EarthSurface.Build(sm.Mesh, ct, null);
            Check(r.Mesh.Validate(false).Count == 0, "Terreno4: la superficie nueva es válida");
            var mine = r.Mesh.ToTin();
            var box = new Bounds2 { MinX = 376050, MinY = 4085000, MaxX = 376530, MaxY = 4085400 };
            double worst, mean;
            int n = CompareSurfaces(mine, t4, box, 20000, out worst, out mean);
            var va = Cube1m(t3, mine); var vb = Cube1m(t3, t4);
            Console.WriteLine("       Terreno4: {0} puntos, |dZ| máx {1:0.0000} m (media {2:0.00000}); desmonte {3:0.0} / {4:0.0}, terraplén {5:0.0} / {6:0.0} m³ (propios / guía); {7} vértices propios, {8} de la guía",
                n, worst, mean, va.Cut, vb.Cut, va.Fill, vb.Fill, mine.VertexCount, t4.VertexCount);
            Check(n > 10000 && worst <= 0.05, "Terreno4: |ΔZ| ≤ 0,05 m frente a la guía en " + n + " puntos al azar (máximo " + worst.ToString("0.0000", CultureInfo.InvariantCulture) + ")");
            Check(Math.Abs(va.Cut - vb.Cut) <= 0.002 * vb.Cut && Math.Abs(va.Fill - vb.Fill) <= 0.002 * vb.Fill, "Terreno4: volúmenes dentro del 0,2 %");
        }

        /// <summary>T4.1 (RF-6, RF-7): volumen objetivo por interpolación lineal y resumen de volúmenes.</summary>
        static void TestEarthVolume()
        {
            var sm = SupFile.ReadMesh(K043("Terreno.SUP"));
            var orig = sm.Mesh.ToTin();
            Func<double, EarthContact> contactFor = c => EarthContact.ByExplanada(orig, EarthPolygon.Create(Explanada1(), c, SlopePair.Default, null), EarthMode.Both);
            // Resumen de volúmenes a 579,428: los de el programa de referencia (mallas de 1 m)
            var ct = contactFor(579.428);
            var sf = EarthSurface.Build(sm.Mesh, ct, null);
            var vol = EarthVolume.Summary(orig, sf.Mesh.ToTin(), sf.Contact, new EarthVolumeOptions());
            Check(Math.Abs(vol.Cut - 88947.6) < 1 && Math.Abs(vol.Fill - 88453.7) < 1, "resumen: desmonte " + vol.Cut.ToString("0.0", CultureInfo.InvariantCulture) + " y terraplén " + vol.Fill.ToString("0.0", CultureInfo.InvariantCulture) + " m³ como el programa de referencia (88 947,6 y 88 453,7)");
            Check(vol.CutArea > 0 && vol.FillArea > 0 && Math.Abs(vol.Net - (vol.Cut - vol.Fill)) < 1e-9 && vol.ToText().Contains("Desmonte"), "resumen: áreas y texto");
            // Propiedad: con las superficies intercambiadas se intercambian desmonte y terraplén
            var rev = EarthVolume.Summary(sf.Mesh.ToTin(), orig, sf.Contact, new EarthVolumeOptions());
            Check(Math.Abs(rev.Cut - vol.Fill) < 1e-6 && Math.Abs(rev.Fill - vol.Cut) < 1e-6, "intercambiando las superficies, desmonte y terraplén se intercambian");
            // Factores de esponjamiento y compactación
            var vf = EarthVolume.Summary(orig, sf.Mesh.ToTin(), sf.Contact, new EarthVolumeOptions { CutFactor = 1.25, FillFactor = 0.9 });
            Check(Math.Abs(vf.Cut - 1.25 * vol.Cut) < 1e-6 && Math.Abs(vf.Fill - 0.9 * vol.Fill) < 1e-6, "los factores multiplican desmonte y terraplén");
            // TIN exacto frente a mallas (≤ 1 %)
            var ve = EarthVolume.Summary(orig, sf.Mesh.ToTin(), null, new EarthVolumeOptions { Method = VolumeMethod.ExactTin });
            Check(Math.Abs(ve.Cut - vol.Cut) / vol.Cut < 0.01 && Math.Abs(ve.Fill - vol.Fill) / vol.Fill < 0.01, "TIN exacto y mallas coinciden al 1 % (" + ve.Cut.ToString("0.0", CultureInfo.InvariantCulture) + " / " + ve.Fill.ToString("0.0", CultureInfo.InvariantCulture) + ")");

            // Volumen objetivo: 580 → 575 → 579,428 (el programa de referencia, búsqueda rápida con el 10 % de tolerancia)
            var t = TargetVolume.Find(sm.Mesh, contactFor, new TargetVolumeOptions { Cota0 = 580, Cota1 = 575 });
            Console.WriteLine("       volumen objetivo: " + t.Steps.Count + " intentos, cota " + t.Cota.ToString("0.000", CultureInfo.InvariantCulture) + "\n" + t.ToText().TrimEnd());
            Check(t.Converged && Math.Abs(t.Cota - 579.428) <= 0.005, "volumen objetivo: la cota sale 579,428 ± 0,005 (" + t.Cota.ToString("0.0000", CultureInfo.InvariantCulture) + ")");
            Check(t.Steps.Count == 3 && t.Steps[0].Cota == 580 && t.Steps[1].Cota == 575, "los dos primeros intentos son las dos cotas dadas y el tercero la interpolada");
            var last = t.Steps[t.Steps.Count - 1];
            Check(Math.Abs(last.Difference) / Math.Max(last.Cut, last.Fill) <= 0.10 && t.Surface != null && t.Volume != null, "la diferencia queda dentro de la tolerancia del 10 %");
            // tolerancia fina: sigue iterando y converge a la cota exacta
            var fine = TargetVolume.Find(sm.Mesh, contactFor, new TargetVolumeOptions { Cota0 = 580, Cota1 = 575, TolerancePercent = 0.05 });
            var lf = fine.Steps[fine.Steps.Count - 1];
            Check(fine.Converged && fine.Steps.Count > 3 && Math.Abs(lf.Difference) / Math.Max(lf.Cut, lf.Fill) <= 0.0005 && Math.Abs(fine.Cota - 579.428) < 0.2, "tolerancia 0,05 %: más intentos y misma cota (" + fine.Cota.ToString("0.0000", CultureInfo.InvariantCulture) + ", " + fine.Steps.Count + " intentos)");
            // segunda cota automática: converge al mismo valor
            var auto = TargetVolume.Find(sm.Mesh, contactFor, new TargetVolumeOptions { Cota0 = 580, TolerancePercent = 1 });
            Check(auto.Converged && Math.Abs(auto.Cota - 579.428) < 0.5, "segunda cota automática: converge (" + auto.Cota.ToString("0.000", CultureInfo.InvariantCulture) + ")");
            // diferencia deseada distinta de cero: el desmonte supera al terraplén en 20 000 m³
            var tgt = TargetVolume.Find(sm.Mesh, contactFor, new TargetVolumeOptions { Cota0 = 580, Cota1 = 575, Target = 20000, TolerancePercent = 1 });
            var lt = tgt.Steps[tgt.Steps.Count - 1];
            Check(tgt.Converged && Math.Abs(lt.Difference - 20000) / Math.Max(lt.Cut, lt.Fill) <= 0.01 && tgt.Cota < 579.428, "diferencia deseada de 20 000 m³: la cota baja (" + tgt.Cota.ToString("0.000", CultureInfo.InvariantCulture) + ")");
        }

        /// <summary>Volumen del prisma de la superficie sobre la cota 0 (suma de área × cota media de cada triángulo): sirve para comparar mallas.</summary>
        static double PrismVolume(TriMesh m)
        {
            double v = 0;
            for (int t = 0; t < m.TriangleCount; t++)
            {
                int a = m.V[3 * t], b = m.V[3 * t + 1], c = m.V[3 * t + 2];
                double area = Math.Abs((m.X[b] - m.X[a]) * (m.Y[c] - m.Y[a]) - (m.X[c] - m.X[a]) * (m.Y[b] - m.Y[a])) / 2;
                v += area * (m.Z[a] + m.Z[b] + m.Z[c]) / 3;
            }
            return v;
        }

        /// <summary>T5.1 (RF-8): vaciado por áreas.</summary>
        static void TestSurfaceClip()
        {
            var bump = GridTin(-200, -200, 20, 20, 20, (x, y) => 100 + 0.001 * (x * x + y * y));
            var mesh = TriMesh.FromTin(bump);
            var poly = new List<XYZ> { new XYZ(3, 7, 0), new XYZ(103, 7, 0), new XYZ(103, 107, 0), new XYZ(3, 107, 0) };
            var inside = SurfaceClip.Clip(mesh, poly, true, null);          // se quita el interior
            var keep = SurfaceClip.Clip(mesh, poly, false, null);           // se quita el exterior
            Check(inside.Mesh.Validate(false).Count == 0 && keep.Mesh.Validate(false).Count == 0 && inside.RemovedTriangles > 0 && keep.RemovedTriangles > 0, "vaciado interior y exterior: mallas válidas");
            double v0 = PrismVolume(mesh), vi = PrismVolume(inside.Mesh), vk = PrismVolume(keep.Mesh);
            Check(Math.Abs(vi + vk - v0) < 1e-6 * v0, "interior + exterior suman el volumen original (" + (vi + vk).ToString("0.0", CultureInfo.InvariantCulture) + " frente a " + v0.ToString("0.0", CultureInfo.InvariantCulture) + ")");
            var rnd = new Random(5);
            int n = 0;
            for (int k = 0; k < 3000; k++)
            {
                double x = -190 + rnd.NextDouble() * 380, y = -190 + rnd.NextDouble() * 380, z0, z1, z2;
                if (!bump.TryGetZ(x, y, out z0)) continue;
                bool inPoly = x > 3 && x < 103 && y > 7 && y < 107;
                bool onEdge = Math.Abs(x - 3) < 1e-3 || Math.Abs(x - 103) < 1e-3 || Math.Abs(y - 7) < 1e-3 || Math.Abs(y - 107) < 1e-3;
                if (onEdge) continue;
                bool has = inside.Mesh.TryGetZ(x, y, out z1), has2 = keep.Mesh.TryGetZ(x, y, out z2);
                if (inPoly) Check(!has && has2 && Math.Abs(z2 - z0) < 1e-9, "dentro de la polilínea: solo está en la superficie que se queda con el interior");
                else Check(has && !has2 && Math.Abs(z1 - z0) < 1e-9, "fuera de la polilínea: solo está en la que se queda con el exterior y no cambia de cota");
                n++;
            }
            Check(n > 1000, "se compararon puntos dentro y fuera (" + n + ")");
            // el borde de la zona vaciada queda como rotura en la capa ROT-VACIADO
            Check(inside.Mesh.Layers.Any(l => l.Name == "ROT-VACIADO") && inside.Mesh.FlaggedEdgeCount > 0, "el borde queda como línea de rotura en ROT-VACIADO");
            var plain = SurfaceClip.Clip(mesh, poly, true, new SurfaceEditOptions { BoundaryAsBreakline = false });
            Check(plain.Mesh.FlaggedEdgeCount == 0, "sin rotura en el borde si no se pide");
            // los vértices nuevos del contorno están sobre la polilínea y sobre el terreno
            var tin = mesh.ToTin();
            int onPoly = 0;
            for (int v = 0; v < inside.Mesh.VertexCount; v++)
            {
                double x = inside.Mesh.X[v], y = inside.Mesh.Y[v];
                bool on = (Math.Abs(x - 3) < 1e-6 || Math.Abs(x - 103) < 1e-6) && y >= 7 - 1e-6 && y <= 107 + 1e-6 || (Math.Abs(y - 7) < 1e-6 || Math.Abs(y - 107) < 1e-6) && x >= 3 - 1e-6 && x <= 103 + 1e-6;
                if (!on) continue;
                double zt;
                Check(tin.TryGetZ(x, y, out zt) && Math.Abs(zt - inside.Mesh.Z[v]) < 1e-9, "los vértices del contorno están a la cota del terreno");
                onPoly++;
            }
            Check(onPoly >= 8, "vértices sobre el contorno (" + onPoly + ")");
            // errores
            string m1 = null, m2 = null;
            try { SurfaceClip.Clip(mesh, new List<XYZ> { new XYZ(0, 0, 0), new XYZ(10, 10, 0), new XYZ(10, 0, 0), new XYZ(0, 10, 0) }, true, null); } catch (SurfaceException e) { m1 = e.Message; }
            try { SurfaceClip.Clip(mesh, new List<XYZ> { new XYZ(5000, 5000, 0), new XYZ(5100, 5000, 0), new XYZ(5100, 5100, 0) }, true, null); } catch (SurfaceException e) { m2 = e.Message; }
            Check(m1 != null && m1.Contains("cruza") && m2 != null && m2.Contains("no cae sobre la superficie"), "polilínea con cruce o fuera de la superficie: error");
            // una polilínea que sobresale de la superficie: avisa y vacía lo que cae dentro
            var big = new List<XYZ> { new XYZ(100, 100, 0), new XYZ(400, 100, 0), new XYZ(400, 400, 0), new XYZ(100, 400, 0) };
            var part = SurfaceClip.Clip(mesh, big, true, null);
            Check(part.Warnings.Any(w => w.Contains("fuera de la superficie")) && part.Mesh.Validate(false).Count == 0 && part.RemovedTriangles > 0, "polilínea que sobresale: aviso y vaciado de lo que cae dentro");
        }

        /// <summary>T5.2 (RF-8): fusión de superficies.</summary>
        static void TestSurfaceMerge()
        {
            var bump = GridTin(-200, -200, 20, 20, 20, (x, y) => 100 + 0.001 * (x * x + y * y));
            var mesh = TriMesh.FromTin(bump);
            var poly = new List<XYZ> { new XYZ(3, 7, 0), new XYZ(103, 7, 0), new XYZ(103, 107, 0), new XYZ(3, 107, 0) };
            // vaciar y fundir lo vaciado devuelve la superficie original
            var hole = SurfaceClip.Clip(mesh, poly, true, null).Mesh;
            var piece = SurfaceClip.Clip(mesh, poly, false, null).Mesh;
            var back = SurfaceMerge.Merge(hole, piece, null);
            Check(back.Mesh.Validate(false).Count == 0 && Math.Abs(PrismVolume(back.Mesh) - PrismVolume(mesh)) < 1e-6 * PrismVolume(mesh), "vaciar y fundir lo vaciado devuelve el volumen original");
            var rnd = new Random(6);
            int n = 0; double worst = 0;
            for (int k = 0; k < 3000; k++)
            {
                double x = -190 + rnd.NextDouble() * 380, y = -190 + rnd.NextDouble() * 380, z0, z1;
                if (!bump.TryGetZ(x, y, out z0) || !back.Mesh.TryGetZ(x, y, out z1)) continue;
                worst = Math.Max(worst, Math.Abs(z0 - z1)); n++;
            }
            Check(n > 2500 && worst < 1e-9, "la superficie fundida tiene en todas partes la cota original (" + n + " puntos, error " + worst + ")");
            // una plataforma proyectada se mete en el terreno: dentro vale 105, lejos no cambia
            var flat = GridTin(-200, -200, 20, 20, 20, (x, y) => 100);
            var plat = TriMesh.FromTin(GridTin(10, 10, 5, 5, 10, (x, y) => 105));      // cuadrado de 50 m a 105
            var merged = SurfaceMerge.Merge(TriMesh.FromTin(flat), plat, null);
            double z;
            Check(merged.Mesh.Validate(false).Count == 0 && merged.RemovedTriangles > 0, "plataforma en el terreno: malla válida y se quita lo de debajo");
            Check(merged.Mesh.TryGetZ(35, 35, out z) && Math.Abs(z - 105) < 1e-9 && merged.Mesh.TryGetZ(-100, -100, out z) && Math.Abs(z - 100) < 1e-9 && merged.Mesh.TryGetZ(150, 150, out z) && Math.Abs(z - 100) < 1e-9, "dentro de la plataforma 105 y lejos del contorno el terreno no cambia");
            // la incluida sale de la base: error
            string msg = null;
            try { SurfaceMerge.Merge(TriMesh.FromTin(flat), TriMesh.FromTin(GridTin(150, 150, 5, 5, 20, (x, y) => 105)), null); } catch (SurfaceException e) { msg = e.Message; }
            Check(msg != null && msg.Contains("sale de la base"), "superficie fuera de la base: error");
            // fusión sucesiva de dos plataformas
            var plat2 = TriMesh.FromTin(GridTin(-90, -90, 4, 4, 10, (x, y) => 95));
            var two = SurfaceMerge.Merge(merged.Mesh, plat2, null);
            Check(two.Mesh.Validate(false).Count == 0 && two.Mesh.TryGetZ(-70, -70, out z) && Math.Abs(z - 95) < 1e-9 && two.Mesh.TryGetZ(35, 35, out z) && Math.Abs(z - 105) < 1e-9, "fusión de una segunda plataforma");
        }

        /// <summary>T5.2 (RF-8): vaciar y fundir lo vaciado con la superficie real de Ejemplo12 (polilínea no alineada con la malla).</summary>
        static void TestSurfaceMergeEjemplo12()
        {
            var sm = SupFile.ReadMesh(K043("Terreno.SUP"));
            var poly = Explanada1();
            var hole = SurfaceClip.Clip(sm.Mesh, poly, true, null);
            var piece = SurfaceClip.Clip(sm.Mesh, poly, false, null);
            Check(hole.Mesh.Validate(false).Count == 0 && piece.Mesh.Validate(false).Count == 0, "Ejemplo12: vaciado interior y exterior válidos");
            var back = SurfaceMerge.Merge(hole.Mesh, piece.Mesh, null);
            double v0 = PrismVolume(sm.Mesh), v1 = PrismVolume(back.Mesh), vh = PrismVolume(hole.Mesh), vp = PrismVolume(piece.Mesh);
            Check(Math.Abs(vh + vp - v0) < 1e-6 * v0, "Ejemplo12: interior + exterior suman el volumen original");
            Check(back.Mesh.Validate(false).Count == 0 && Math.Abs(v1 - v0) < 1e-6 * v0, "Ejemplo12: fundir lo vaciado devuelve el volumen original (" + v1.ToString("0.0", CultureInfo.InvariantCulture) + " frente a " + v0.ToString("0.0", CultureInfo.InvariantCulture) + ")");
        }

        /// <summary>RNF-2: una explanada de 100 vértices sobre un TIN de 100 000 triángulos en ≤ 5 s (y el volumen objetivo en ≤ 10 s).</summary>
        static void TestEarthPerformance()
        {
            var tin = GridTin(0, 0, 224, 224, 5, (x, y) => 100 + 6 * Math.Sin(x / 60.0) + 4 * Math.Cos(y / 45.0) + 0.002 * (x - 560) * (y - 560) / 10);
            var mesh = TriMesh.FromTin(tin);
            Check(tin.TriangleCount > 100000, "TIN de " + tin.TriangleCount + " triángulos");
            var circle = new List<XYZ>();
            for (int i = 0; i < 100; i++) { double a = 2 * Math.PI * i / 100; circle.Add(new XYZ(560 + 180 * Math.Cos(a), 560 + 150 * Math.Sin(a), 0)); }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var ct = EarthContact.ByExplanada(tin, EarthPolygon.Create(circle, 100, SlopePair.Default, null), EarthMode.Both);
            var sf = EarthSurface.Build(mesh, ct, null);
            long ms = sw.ElapsedMilliseconds;
            Check(sf.Mesh.Validate(false).Count == 0 && ct.Rings.Count >= 1, "explanada de 100 vértices: superficie válida");
            Console.WriteLine("       explanada de 100 vértices sobre {0} triángulos: contacto de {1} vértices y superficie en {2} ms", tin.TriangleCount, sf.Contact.Count, ms);
            Check(ms <= 5000, "explanada de 100 vértices sobre 100 000 triángulos en ≤ 5 s (" + ms + " ms)");
            sw.Restart();
            var t = TargetVolume.Find(mesh, c => EarthContact.ByExplanada(tin, EarthPolygon.Create(circle, c, SlopePair.Default, null), EarthMode.Both), new TargetVolumeOptions { Cota0 = 100, Cota1 = 95, TolerancePercent = 5 });
            long ms2 = sw.ElapsedMilliseconds;
            Console.WriteLine("       volumen objetivo en {0} intentos: {1} ms (cota {2:0.000})", t.Steps.Count, ms2, t.Cota);
            Check(ms2 <= 10000, "volumen objetivo en ≤ 10 s (" + ms2 + " ms)");
        }

        /// <summary>Cota esperada de la superficie nueva de una variante: el terreno recortado por la explanada y el techo del movimiento elegido.</summary>
        static double ExpectedVariantZ(Tin terrain, EarthContact ct, double x, double y, double cota, bool cutOnly)
        {
            double zt;
            if (!terrain.TryGetZ(x, y, out zt)) return double.NaN;
            if (ct.Poly.Contains(x, y)) return cutOnly ? Math.Min(zt, cota) : Math.Max(zt, cota);
            double zr;
            if (cutOnly) return ct.CutRoof.TryGetZ(x, y, out zr) && zt > zr ? zr : zt;
            return ct.FillRoof.TryGetZ(x, y, out zr) && zt < zr ? zr : zt;
        }

        /// <summary>T3.3 (RF-4): superficie nueva de las variantes solo desmonte y solo terraplén con una explanada que corta el terreno.</summary>
        static void TestEarthVariantSurface()
        {
            var sq = new List<XYZ> { new XYZ(3, 7, 0), new XYZ(103, 7, 0), new XYZ(103, 107, 0), new XYZ(3, 107, 0) };
            var hill = GridTin(-300, -300, 30, 30, 20, (x, y) => 100 + 0.1 * x);
            var mHill = TriMesh.FromTin(hill);
            var poly = EarthPolygon.Create(sq, 105, SlopePair.Default, null);
            var area = new Bounds2 { MinX = -200, MinY = -150, MaxX = 300, MaxY = 250 };
            foreach (bool cutOnly in new[] { true, false })
            {
                var ct = EarthContact.ByExplanada(hill, poly, cutOnly ? EarthMode.CutOnly : EarthMode.FillOnly);
                var r = EarthSurface.Build(mHill, ct, null);
                string what = cutOnly ? "solo desmonte" : "solo terraplén";
                Check(r.Mesh.Validate(false).Count == 0, "ladera, " + what + ": superficie válida");
                var tin = mHill.ToTin();
                var rnd = new Random(33);
                int n = 0; double worst = 0;
                for (int k = 0; k < 4000; k++)
                {
                    double x = area.MinX + rnd.NextDouble() * area.Width, y = area.MinY + rnd.NextDouble() * area.Height, z;
                    double e = ExpectedVariantZ(tin, ct, x, y, 105, cutOnly);
                    if (double.IsNaN(e) || !r.Mesh.TryGetZ(x, y, out z)) continue;
                    worst = Math.Max(worst, Math.Abs(z - e)); n++;
                }
                Check(n > 1500 && worst < 1e-6, "ladera, " + what + ": cota igual a la esperada en " + n + " puntos (error máximo " + worst.ToString("0.000000", CultureInfo.InvariantCulture) + ")");
            }
            // desmonte(solo desmonte) + terraplén(solo terraplén) = el movimiento completo
            var both = EarthContact.ByExplanada(hill, poly, EarthMode.Both); var sb = EarthSurface.Build(mHill, both, null);
            var cutC = EarthContact.ByExplanada(hill, poly, EarthMode.CutOnly); var sc = EarthSurface.Build(mHill, cutC, null);
            var fillC = EarthContact.ByExplanada(hill, poly, EarthMode.FillOnly); var sf = EarthSurface.Build(mHill, fillC, null);
            var vb = EarthVolume.Summary(hill, sb.Mesh.ToTin(), null, new EarthVolumeOptions { Method = VolumeMethod.ExactTin });
            var vc = EarthVolume.Summary(hill, sc.Mesh.ToTin(), null, new EarthVolumeOptions { Method = VolumeMethod.ExactTin });
            var vf = EarthVolume.Summary(hill, sf.Mesh.ToTin(), null, new EarthVolumeOptions { Method = VolumeMethod.ExactTin });
            Check(vc.Fill < 1e-6 * vb.Cut && vf.Cut < 1e-6 * vb.Fill && Math.Abs(vc.Cut - vb.Cut) < 2e-3 * vb.Cut && Math.Abs(vf.Fill - vb.Fill) < 2e-3 * vb.Fill,
                "ladera: el desmonte de «solo desmonte» y el terraplén de «solo terraplén» suman el movimiento completo (" + vc.Cut.ToString("0.0", CultureInfo.InvariantCulture) + " + " + vf.Fill.ToString("0.0", CultureInfo.InvariantCulture) + " frente a " + vb.Cut.ToString("0.0", CultureInfo.InvariantCulture) + " / " + vb.Fill.ToString("0.0", CultureInfo.InvariantCulture) + ")");
            // Ejemplo12 (explanada que corta el terreno): las variantes dan los volúmenes de el programa de referencia de cada tipo
            var sm = SupFile.ReadMesh(K043("Terreno.SUP"));
            var orig = sm.Mesh.ToTin();
            var e1 = EarthPolygon.Create(Explanada1(), 579.428, SlopePair.Default, null);
            var c1 = EarthContact.ByExplanada(orig, e1, EarthMode.CutOnly); var s1 = EarthSurface.Build(sm.Mesh, c1, null);
            var c2 = EarthContact.ByExplanada(orig, e1, EarthMode.FillOnly); var s2 = EarthSurface.Build(sm.Mesh, c2, null);
            var v1 = EarthVolume.Summary(orig, s1.Mesh.ToTin(), null, new EarthVolumeOptions());
            var v2 = EarthVolume.Summary(orig, s2.Mesh.ToTin(), null, new EarthVolumeOptions());
            Console.WriteLine("       Ejemplo12 solo desmonte: desmonte {0:0.0}, terraplén {1:0.0}; solo terraplén: desmonte {2:0.0}, terraplén {3:0.0} m³", v1.Cut, v1.Fill, v2.Cut, v2.Fill);
            Check(s1.Mesh.Validate(false).Count == 0 && s2.Mesh.Validate(false).Count == 0, "Ejemplo12: las dos variantes dan una superficie válida");
            Check(Math.Abs(v1.Cut - 88947.6) < 0.003 * 88947.6 && v1.Fill < 1 && Math.Abs(v2.Fill - 88453.7) < 0.003 * 88453.7 && v2.Cut < 1, "Ejemplo12: solo desmonte = 88 947,6 m³ de desmonte y solo terraplén = 88 453,7 m³ de terraplén (el programa de referencia) y nada del otro tipo");
        }

        static double DistSeg(EarthPolygon p, int i, double x, double y)
        {
            int j = (i + 1) % p.N;
            double dx = p.X[j] - p.X[i], dy = p.Y[j] - p.Y[i], l2 = dx * dx + dy * dy;
            double t = Math.Max(0, Math.Min(1, ((x - p.X[i]) * dx + (y - p.Y[i]) * dy) / l2));
            double qx = p.X[i] + t * dx, qy = p.Y[i] + t * dy;
            return Math.Sqrt((x - qx) * (x - qx) + (y - qy) * (y - qy));
        }
    }
}
