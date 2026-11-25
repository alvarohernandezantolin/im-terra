using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static List<PolyVertex> PV(params double[] xyb)
        {
            var l = new List<PolyVertex>();
            for (int i = 0; i + 2 < xyb.Length + 1; i += 3) l.Add(new PolyVertex(xyb[i], xyb[i + 1], xyb[i + 2]));
            return l;
        }

        static string Pcs(List<PolyPiece> ps)
        {
            return string.Join(" | ", ps.Select(p => p.Sheet + ":" + string.Join(">", p.Vertices.Select(v => v.X.ToString("0.###") + "," + v.Y.ToString("0.###")))));
        }

        /// <summary>Spec 029a, RF-3 y RF-4: hojas tocadas y partido frente al dibujo de prueba de el programa de referencia (§36), más casos sintéticos.</summary>
        static void TestSheetSplit()
        {
            var g = SheetGrid.Create(0, 0, 5000, 5000, 1188, 840, 1000, 100);

            // línea (500,500)-(4500,3200): los 7 tramos de el programa de referencia (coordenadas ≤ 1 mm)
            var segs = SheetSplit.SplitPolyline(g, PV(500, 500, 0, 4500, 3200, 0), false);
            double[][] expect =
            {
                new[] { 500.0, 500, 1003.7037037037, 840 }, new[] { 1003.7037037037, 840, 1188, 964.4 }, new[] { 1188.0, 964.4, 2248.14814814815, 1680 },
                new[] { 2248.14814814815, 1680, 2376, 1766.3 }, new[] { 2376.0, 1766.3, 3492.59259259259, 2520 }, new[] { 3492.59259259259, 2520, 3564, 2568.2 },
                new[] { 3564.0, 2568.2, 4500, 3200 },
            };
            Check(segs.Count == 7, "línea diagonal: 7 tramos, obtuve " + segs.Count + " → " + Pcs(segs));
            for (int i = 0; i < Math.Min(7, segs.Count); i++)
            {
                var p = segs[i]; var e = expect[i];
                Check(p.Vertices.Count == 2 && Near(p.Vertices[0].X, e[0], 1e-3) && Near(p.Vertices[0].Y, e[1], 1e-3) && Near(p.Vertices[1].X, e[2], 1e-3) && Near(p.Vertices[1].Y, e[3], 1e-3), "tramo " + (i + 1) + " de la diagonal");
            }
            var touched = segs.Select(p => p.Sheet).Distinct().Count();
            Check(touched == 7, "la diagonal toca 7 hojas distintas");
            // el programa de referencia omitió la hoja (0,840) que la línea pisa entre x 1003,7 y 1188: el criterio geométrico la incluye
            var s0840 = g.Sheets.First(s => Near(s.X0, 0, 1e-9) && Near(s.Y0, 840, 1e-9));
            Check(segs.Any(p => p.Sheet == s0840.Index), "criterio geométrico: la hoja (0,840) rozada por la diagonal se incluye");

            // línea casi vertical (3000,200)-(3200,4800): 6 tramos con los puntos de el programa de referencia
            var v = SheetSplit.SplitPolyline(g, PV(3000, 200, 0, 3200, 4800, 0), false);
            Check(v.Count == 6, "línea casi vertical: 6 tramos, obtuve " + v.Count);
            Check(Near(v[0].Vertices[1].X, 3027.82608695652, 1e-3) && Near(v[0].Vertices[1].Y, 840, 1e-9), "primer corte de la casi vertical");
            Check(Near(v[4].Vertices[1].X, 3173.91304347826, 1e-3) && Near(v[4].Vertices[1].Y, 4200, 1e-9), "último corte de la casi vertical");

            // polilínea con arco (oráculo de el programa de referencia: partida en x = 1188 en dos polilíneas de 3 vértices; el corte cae en y = 355,0926)
            double th = 2 * (Math.Atan2(400, 500) - Math.Atan2(100, 800));
            double bulge = Math.Tan(th / 4);
            var pl = SheetSplit.SplitPolyline(g, PV(200, 200, 0, 1000, 300, bulge, 1500, 700, 0, 2000, 600, 0), false);
            Check(pl.Count == 2, "polilínea con arco: 2 trozos, obtuve " + pl.Count + " → " + Pcs(pl));
            if (pl.Count == 2)
            {
                Check(pl[0].Vertices.Count == 3 && pl[1].Vertices.Count == 3, "cada trozo con 3 vértices");
                Check(Near(pl[0].Vertices[2].X, 1188, 1e-6) && Near(pl[0].Vertices[2].Y, 355.0926326, 1e-3), "corte del arco en x = 1188, y = 355,0926");
                Check(Near(pl[1].Vertices[0].X, 1188, 1e-6) && Near(pl[1].Vertices[0].Y, 355.0926326, 1e-3), "el segundo trozo empieza en el corte");
                Check(Math.Abs(pl[0].Vertices[1].Bulge) > 0.05 && Math.Abs(pl[1].Vertices[0].Bulge) > 0.05, "los dos trozos del arco conservan su curvatura");
                // la curvatura se reparte: los dos barridos suman el original
                double sw = 4 * Math.Atan(pl[0].Vertices[1].Bulge) + 4 * Math.Atan(pl[1].Vertices[0].Bulge);
                Check(Near(sw, th, 1e-9), "los barridos de los dos trozos suman el original");
            }

            // círculo y arco que cruzan un borde: se parten por ángulos; el círculo entero en una hoja no se toca
            var cs = SheetSplit.SplitCircle(g, 1188, 1400, 100);
            Check(cs.Count == 2, "círculo sobre el borde x = 1188: 2 arcos, obtuve " + cs.Count);
            Check(Near(cs.Sum(a => a.A1 - a.A0), 2 * Math.PI, 1e-9), "los arcos suman la circunferencia");
            var cin = SheetSplit.SplitCircle(g, 1500, 1200, 100);
            Check(cin.Count == 1 && cin[0].Full, "círculo dentro de una hoja: entero");
            var ar = SheetSplit.SplitArc(g, 1300, 1000, 200, 0, Math.PI);
            Check(ar.Count == 2 && Near(ar[0].A1, ar[1].A0, 1e-9) && Near(ar[0].A0, 0, 1e-9) && Near(ar[1].A1, Math.PI, 1e-9), "arco de 1100 a 1500 en x = 1188: 2 trozos contiguos");
            double acut = Math.Acos((1188 - 1300) / 200.0);
            Check(ar.Count == 2 && Near(ar[0].A1, acut, 1e-9), "el corte del arco cae en el ángulo del borde");

            // asignación de puntos (texto, inserciones)
            Check(SheetSplit.SheetIndexAt(g, 1180, 500) == g.Sheets.First(s => s.Col == 0 && s.Row == 0).Index, "texto en (1180,500): hoja (0,0)");
            Check(SheetSplit.SheetIndexAt(g, -10, 0) == -1 && SheetSplit.SheetIndexAt(g, 0, 99999) == -1, "fuera de la matriz: -1");
            Check(SheetSplit.SheetIndexAt(g, 1188, 0) == g.Sheets.First(s => s.Col == 1 && s.Row == 0).Index, "en el borde, a la hoja de arriba/derecha");

            // casos sintéticos: polilínea cerrada entera dentro; cerrada cruzando un borde (el trozo que cierra se une al primero); sin cortes; recta sobre un borde
            var rect = SheetSplit.SplitPolyline(g, PV(100, 100, 0, 500, 100, 0, 500, 500, 0, 100, 500, 0), true);
            Check(rect.Count == 1 && rect[0].Closed && rect[0].Vertices.Count == 4, "cerrada dentro de una hoja: una pieza cerrada");
            var rect2 = SheetSplit.SplitPolyline(g, PV(1000, 100, 0, 1400, 100, 0, 1400, 500, 0, 1000, 500, 0), true);
            Check(rect2.Count == 2 && rect2.All(p => !p.Closed), "cerrada que cruza x = 1188: 2 piezas abiertas, obtuve " + Pcs(rect2));
            Check(Near(rect2.Sum(p => PolyLen(p)), 1600, 1e-6), "las piezas suman el perímetro (1600)");
            var onEdge = SheetSplit.SplitPolyline(g, PV(1188, 100, 0, 1188, 700, 0), false);
            Check(onEdge.Count == 1, "recta sobre un borde: una sola pieza");
            var tiny = SheetSplit.SplitPolyline(g, PV(1187.9999999, 100, 0, 1188.0000001, 100, 0), false);
            Check(tiny.Count >= 1, "segmento diminuto sobre un borde no falla");
        }

        static double PolyLen(PolyPiece p)
        {
            double l = 0;
            for (int i = 0; i + 1 < p.Vertices.Count; i++) l += Math.Sqrt(Math.Pow(p.Vertices[i + 1].X - p.Vertices[i].X, 2) + Math.Pow(p.Vertices[i + 1].Y - p.Vertices[i].Y, 2));
            if (p.Closed && p.Vertices.Count > 1) l += Math.Sqrt(Math.Pow(p.Vertices[0].X - p.Vertices[p.Vertices.Count - 1].X, 2) + Math.Pow(p.Vertices[0].Y - p.Vertices[p.Vertices.Count - 1].Y, 2));
            return l;
        }

        /// <summary>Spec 029a, RNF-2 y RF-10: nombres, prefijo y rendimiento.</summary>
        static void TestSheetNamesAndPerf()
        {
            Check(SheetNames.ValidPrefix("h") && SheetNames.ValidPrefix("") && !SheetNames.ValidPrefix("a:b") && !SheetNames.ValidPrefix("a\\b"), "prefijo sin ':' ni '\\'");
            Check(SheetNames.FileName("sh", "m01") == "shm01.dwg" && SheetNames.FileName("sh", "m01", ".dwg") == "shm01.dwg", "fichero: nombre elegido + texto de la hoja");
            Check(SheetNames.FileName("a/b*c", "m?1") == "a_b_cm_1.dwg", "caracteres no válidos de fichero sustituidos");
            Check(SheetNames.LayoutName("m01") == "m01" && SheetNames.LayoutName("a<b>") == "a_b_", "nombre de presentación sin caracteres prohibidos");
            Check(SheetNames.Unique(new[] { "m01", "m01", "m02", "m01" }).SequenceEqual(new[] { "m01", "m01_2", "m02", "m01_3" }), "nombres repetidos numerados");

            // rendimiento: 500 hojas y 50 000 segmentos
            var g = SheetGrid.Create(0, 0, 25 * 1188, 20 * 840, 1188, 840, 1000, 100);
            Check(g.Sheets.Count == 500, "500 hojas");
            var rnd = new Random(7);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int pieces = 0;
            for (int i = 0; i < 50000; i++)
            {
                double x = rnd.NextDouble() * 25 * 1188, y = rnd.NextDouble() * 20 * 840;
                pieces += SheetSplit.SplitPolyline(g, PV(x, y, 0, x + rnd.NextDouble() * 3000 - 1500, y + rnd.NextDouble() * 3000 - 1500, 0), false).Count;
            }
            sw.Stop();
            Check(pieces >= 50000 && sw.ElapsedMilliseconds < 2000, "50 000 segmentos en " + sw.ElapsedMilliseconds + " ms (≤ 2000) con " + pieces + " piezas");
        }
    }
}
