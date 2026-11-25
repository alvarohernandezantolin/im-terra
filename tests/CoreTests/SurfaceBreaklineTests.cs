using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static SurfaceBreakline SurfLine(bool closed, params double[] xyz)
        {
            var l = new SurfaceBreakline { Closed = closed };
            for (int i = 0; i + 2 < xyz.Length; i += 3) l.Points.Add(new XYZ(xyz[i], xyz[i + 1], xyz[i + 2]));
            return l;
        }

        static void TestSurfaceBreaklines()
        {
            double N = double.NaN;
            var pts = new List<XYZ> { new XYZ(0, 0, 10), new XYZ(10, 0, 20), new XYZ(10, 10, 30), new XYZ(0, 10, 40) };

            // Cota del punto topográfico coincidente (≤ 0,001) o, si no hay punto, de la polilínea
            var d = BreaklineSet.Normalize(pts, new[] { SurfLine(false, 0.0005, 0, N, 10, 0.001, N, 5, 5, 77) }, 0.001, 0.001);
            Check(d.Vertices.Count == 3 && d.Segments.Count == 2, "3 vértices y 2 segmentos: " + d.Vertices.Count + ", " + d.Segments.Count);
            Check(d.Vertices[0].PointIndex == 0 && d.Vertices[0].Z == 10 && d.Vertices[0].X == 0, "el primer vértice toma el punto 0 (a 0,0005)");
            Check(d.Vertices[1].PointIndex == 1 && d.Vertices[1].Z == 20, "el segundo toma el punto 1 (a 0,001 exacto: se incluye)");
            Check(d.Vertices[2].PointIndex == -1 && d.Vertices[2].Z == 77, "el tercero no tiene punto: cota de la polilínea");
            Check(d.SnappedToPoints == 2 && d.NullZ == 0 && d.Warnings.Count == 0, "contadores: 2 coincidentes, sin cotas nulas");

            // Fuera de la distancia: el punto no se usa
            d = BreaklineSet.Normalize(pts, new[] { SurfLine(false, 0.0011, 0, 3, 10, 0, 4) }, 0.001, 0.001);
            Check(d.Vertices[0].PointIndex == -1 && d.Vertices[0].Z == 3 && d.Vertices[1].PointIndex == 1, "a 0,0011 no coincide");

            // Cota nula: sin punto y sin cota
            d = BreaklineSet.Normalize(pts, new[] { SurfLine(false, 3, 3, N, 7, 7, 5) }, 0.001, 0.001);
            Check(d.NullZ == 1 && !d.Vertices[0].HasZ && d.Warnings.Count == 1, "un vértice sin cota con aviso");

            // Vértices consecutivos repetidos
            d = BreaklineSet.Normalize(pts, new[] { SurfLine(false, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2.0004, 2) }, 0.001, 0.001);
            Check(d.Vertices.Count == 2 && d.Segments.Count == 1, "los vértices repetidos se unen: " + d.Vertices.Count + " vértices, " + d.Segments.Count + " segmentos");

            // Cerrada: n segmentos; con el último vértice igual al primero no se duplica; abierta: n-1
            var sq = new[] { 0.0, 0, 1, 4, 0, 1, 4, 4, 1, 0, 4, 1 };
            Check(BreaklineSet.Normalize(null, new[] { SurfLine(true, sq) }, 0.001, 0.001).Segments.Count == 4, "cerrada de 4 vértices: 4 segmentos");
            Check(BreaklineSet.Normalize(null, new[] { SurfLine(false, sq) }, 0.001, 0.001).Segments.Count == 3, "abierta de 4 vértices: 3 segmentos");
            var sqClosedExplicit = sq.Concat(new[] { 0.0, 0, 1 }).ToArray();
            var dc = BreaklineSet.Normalize(null, new[] { SurfLine(true, sqClosedExplicit) }, 0.001, 0.001);
            Check(dc.Vertices.Count == 4 && dc.Segments.Count == 4, "cerrada con el primer vértice repetido al final: 4 vértices y 4 segmentos");

            // Roturas que comparten vértice: uno solo; cotas distintas = media con aviso; nula + cota = la cota
            var a = SurfLine(false, 0, 0, 10, 5, 5, 20);
            var b = SurfLine(false, 5, 5, 30, 9, 9, 40);
            var c = SurfLine(false, 9, 9, N, 12, 12, 50);
            d = BreaklineSet.Normalize(null, new[] { a, b, c }, 0.001, 0.001);
            Check(d.Vertices.Count == 4 && d.Segments.Count == 3, "vértices compartidos: 4 únicos y 3 segmentos");
            Check(Math.Abs(d.Vertices[1].Z - 25) < 1e-12 && d.ConflictingZ == 1 && d.Warnings.Count == 1, "cotas distintas en un vértice compartido: media 25 y aviso");
            Check(d.Vertices[2].Z == 40 && d.NullZ == 0, "cota nula + cota = la cota");

            // Una polilínea con un solo vértice o con todos iguales no da segmentos
            d = BreaklineSet.Normalize(null, new[] { SurfLine(false, 1, 1, 1), SurfLine(false, 2, 2, 2, 2, 2, 2) }, 0.001, 0.001);
            Check(d.Segments.Count == 0 && d.SkippedDegenerate == 2, "polilíneas degeneradas descartadas: " + d.SkippedDegenerate);

            // Capas y colores se conservan por segmento
            var l1 = SurfLine(false, 0, 0, 1, 5, 0, 1); l1.Layer = "ROT-A"; l1.Color = 3;
            var l2 = SurfLine(false, 0, 5, 1, 5, 5, 1); l2.Layer = "ROT-B"; l2.Color = 5;
            d = BreaklineSet.Normalize(null, new[] { l1, l2 }, 0.001, 0.001);
            Check(d.Segments[0].Layer == "ROT-A" && d.Segments[0].Color == 3 && d.Segments[1].Layer == "ROT-B" && d.Segments[1].Color == 5, "capas y colores por segmento");

            // Sin roturas, nulas o con coordenadas no válidas
            Check(BreaklineSet.Normalize(pts, null, 0.001, 0.001).Segments.Count == 0, "sin roturas");
            d = BreaklineSet.Normalize(null, new[] { SurfLine(false, 0, 0, 1, N, 3, 1, 5, 5, 1) }, 0.001, 0.001);
            Check(d.Vertices.Count == 2 && d.Segments.Count == 1, "un vértice con X no válida se ignora");
        }
    }
}
