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
