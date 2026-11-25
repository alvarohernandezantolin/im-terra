using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Cuántas aristas interiores sin indicadores incumplen el criterio local de Delaunay.</summary>
        static int SurfNonDelaunay(TriMesh m)
        {
            int bad = 0;
            for (int t = 0; t < m.TriangleCount; t++)
                for (int i = 0; i < 3; i++)
                {
                    int s = m.N[3 * t + i];
                    if (s < t) continue; // -1 (borde) o ya revisada
                    int u = m.V[3 * t + i], v = m.V[3 * t + (i + 1) % 3], w = m.V[3 * t + (i + 2) % 3];
                    if (m.GetEdgeFlags(u, v) != 0) continue;
                    int j = m.IndexOf(s, v);
                    int x = m.V[3 * s + (j + 2) % 3];
                    if (GeomPredicates.InCircle(m.X[u], m.Y[u], m.X[v], m.Y[v], m.X[w], m.Y[w], m.X[x], m.Y[x]) > 0) bad++;
                }
            return bad;
        }

        static bool SurfHasEdge(TriMesh m, int a, int b)
        {
            int t, i;
            return m.FindEdge(a, b, out t, out i) || m.FindEdge(b, a, out t, out i);
        }

        static void TestSurfaceForceSegments()
        {
            // Una arista que ya existe solo recibe el indicador
            var g = SurfGridMesh(6, 6);
            int before = g.TriangleCount;
            ConstrainedTriangulator.InsertSegment(g, 0, 7, TriMesh.EdgeBreak);
            Check(g.GetEdgeFlags(0, 7) == TriMesh.EdgeBreak && g.TriangleCount == before && g.Validate().Count == 0, "arista existente: solo se marca");

            // Diagonal contraria en una celda: un intercambio
            g = SurfGridMesh(3, 3);
            ConstrainedTriangulator.InsertSegment(g, 1, 3, TriMesh.EdgeBreak); // (1,0)-(0,1), la celda tiene la diagonal 0-4
            Check(SurfHasEdge(g, 1, 3) && g.GetEdgeFlags(1, 3) == TriMesh.EdgeBreak && !SurfHasEdge(g, 0, 4), "diagonal contraria forzada");
            Check(g.Validate().Count == 0 && g.TriangleCount == 8 && SurfNonDelaunay(g) == 0, "malla válida y Delaunay: " + string.Join(" | ", g.Validate()));

            // Segmento que pasa por otros vértices de la rejilla: la antidiagonal (5,0)-(0,5) de una rejilla de 6 x 6 pasa por 4 vértices
            g = SurfGridMesh(6, 6);
            ConstrainedTriangulator.InsertSegment(g, 5, 30, TriMesh.EdgeBreak);
            int[] along = { 5, 10, 15, 20, 25, 30 };
            bool allEdges = true;
            for (int k = 0; k + 1 < along.Length; k++) if (!SurfHasEdge(g, along[k], along[k + 1]) || g.GetEdgeFlags(along[k], along[k + 1]) != TriMesh.EdgeBreak) allEdges = false;
            Check(allEdges, "cada tramo entre vértices colineales es arista de rotura");
            Check(g.Validate().Count == 0 && g.FlaggedEdgeCount == 5 && SurfNonDelaunay(g) == 0, "malla válida con 5 aristas marcadas: " + string.Join(" | ", g.Validate()));
            Check(g.EdgeCount() == g.VertexCount + g.TriangleCount - 1, "Euler");

            // Segmento largo oblicuo sin vértices intermedios: de (0,0) a (5,3) en la rejilla de paso 1... pasa por la rejilla sin tocar otros nodos
            g = SurfGridMesh(6, 6);
            ConstrainedTriangulator.InsertSegment(g, 0, 3 * 6 + 5, TriMesh.EdgeBreak);
            Check(SurfHasEdge(g, 0, 23) && g.GetEdgeFlags(0, 23) == TriMesh.EdgeBreak, "segmento oblicuo largo forzado");
            Check(g.Validate().Count == 0 && g.TriangleCount == 50 && SurfNonDelaunay(g) == 0, "malla válida: " + string.Join(" | ", g.Validate()) + " (T=" + g.TriangleCount + ")");

            // Cruzar una arista con indicadores: error y malla sin cambios
            g = SurfGridMesh(6, 6);
            ConstrainedTriangulator.InsertSegment(g, 6, 11, TriMesh.EdgeBreak);        // horizontal en y = 1
            var vBefore = (int[])g.V.Clone(); var flagsBefore = g.FlaggedEdgeCount;
            bool threw = false;
            try { ConstrainedTriangulator.InsertSegment(g, 2, 15, TriMesh.EdgeBreak); } // de (2,0) a (3,2): corta la horizontal y = 1 entre x = 2 y x = 3
            catch (SurfaceException) { threw = true; }
            Check(threw, "un segmento que cruza una rotura lanza SurfaceException");
            Check(g.V.SequenceEqual(vBefore) && g.FlaggedEdgeCount == flagsBefore && g.Validate().Count == 0, "la malla queda sin cambios tras el error");

            // Segmentos aleatorios sobre 300 puntos con coordenadas UTM: los que no se cruzan se fuerzan, la malla sigue siendo válida
            var pts = SurfRandom(300, 21, 200, 330000, 4080000);
            var r = SurfaceBuilder.Build(pts, null);
            var m = r.Mesh;
            var rnd = new Random(77);
            int ok = 0, crossing = 0;
            var forced = new List<int[]>();
            for (int n = 0; n < 60; n++)
            {
                int a = rnd.Next(m.VertexCount), b = rnd.Next(m.VertexCount);
                if (a == b) continue;
                double dx = m.X[a] - m.X[b], dy = m.Y[a] - m.Y[b];
                if (dx * dx + dy * dy > 60 * 60) continue; // segmentos cortos para que haya varios sin cruces
                try { ConstrainedTriangulator.InsertSegment(m, a, b, TriMesh.EdgeBreak); ok++; forced.Add(new[] { a, b }); }
                catch (SurfaceException) { crossing++; }
                var e = m.Validate();
                if (e.Count > 0) { Check(false, "malla no válida tras el segmento " + n + ": " + e[0]); break; }
            }
            Check(ok >= 10, "se forzaron al menos 10 segmentos aleatorios (" + ok + ", rechazados por cruce: " + crossing + ")");
            Check(m.FlaggedEdgeCount >= ok, "las aristas marcadas son al menos los segmentos forzados (" + m.FlaggedEdgeCount + ")");
            Check(SurfNonDelaunay(m) == 0, "las aristas sin indicadores cumplen el criterio de Delaunay: " + SurfNonDelaunay(m) + " incumplen");
            Check(m.EdgeCount() == m.VertexCount + m.TriangleCount - 1, "Euler tras forzar segmentos");

            // Un extremo fuera del mapa no existe: índice inválido
            Check(SurfThrows(() => ConstrainedTriangulator.InsertSegment(m, 0, m.VertexCount + 5, 1)), "vértice inexistente: error");
        }

        /// <summary>Casos degenerados: puntos en una rejilla entera (muchos colineales y cocirculares) y cientos de segmentos aleatorios.</summary>
        static void TestSurfaceForceSegmentsStress()
        {
            int totalOk = 0, totalRejected = 0, totalThrough = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var rnd = new Random(seed);
                var pts = new List<XYZ>();
                for (int k = 0; k < 120; k++) pts.Add(new XYZ(330000 + rnd.Next(0, 12), 4080000 + rnd.Next(0, 12), rnd.NextDouble()));
                var m = SurfaceBuilder.Build(pts, null).Mesh;
                for (int n = 0; n < 40; n++)
                {
                    int a = rnd.Next(m.VertexCount), b = rnd.Next(m.VertexCount);
                    if (a == b) continue;
                    int flagsBefore = m.FlaggedEdgeCount;
                    try { ConstrainedTriangulator.InsertSegment(m, a, b, TriMesh.EdgeBreak); totalOk++; if (m.FlaggedEdgeCount - flagsBefore > 1) totalThrough++; }
                    catch (SurfaceException) { totalRejected++; }
                    var e = m.Validate();
                    if (e.Count > 0) { Check(false, "malla no válida (semilla " + seed + ", segmento " + n + "): " + e[0]); return; }
                }
                Check(SurfNonDelaunay(m) == 0, "semilla " + seed + ": aristas sin indicadores no Delaunay: " + SurfNonDelaunay(m));
                Check(m.EdgeCount() == m.VertexCount + m.TriangleCount - 1, "semilla " + seed + ": Euler");
            }
            Check(totalOk > 100 && totalThrough > 5, "segmentos forzados " + totalOk + ", rechazados " + totalRejected + ", divididos en vértices intermedios " + totalThrough);
        }
    }
}
