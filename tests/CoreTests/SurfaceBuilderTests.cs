using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static bool SurfThrows(Action a)
        {
            try { a(); }
            catch (SurfaceException) { return true; }
            return false;
        }

        static void TestSurfaceBuildBasic()
        {
            // Mismo resultado que TinBuilder (mismo Delaunay)
            var pts = SurfRandom(500, 5, 100, 330000, 4080000);
            int dup;
            var tin = TinBuilder.Build(pts, new TinBuildOptions(), out dup);
            var r = SurfaceBuilder.Build(pts, null);
            Check(r.Mesh.TriangleCount == tin.TriangleCount && r.Mesh.VertexCount == tin.VertexCount, "mismo número de triángulos y vértices que TinBuilder");
            Check(r.Mesh.Validate().Count == 0, "malla válida: " + string.Join(" | ", r.Mesh.Validate()));
            Check(r.Duplicates == 0 && r.RemovedMaxEdge == 0 && r.RemovedFlat == 0, "sin descartes");
            Check(r.Mesh.EdgeCount() == r.Mesh.VertexCount + r.Mesh.TriangleCount - 1, "relación de Euler");
            Check(r.Mesh.CountBoundaryLoops() == 1, "un único contorno");

            // Duplicados (misma planta, a menos de la tolerancia), NaN y puntos en lista
            var l = new List<XYZ>(pts);
            l.Add(new XYZ(pts[0].X, pts[0].Y, 99));
            l.Add(new XYZ(pts[1].X + 0.0004, pts[1].Y, 99));
            l.Add(new XYZ(double.NaN, 1, 1));
            l.Add(new XYZ(1, 1, double.NaN));
            var r2 = SurfaceBuilder.Build(l, null);
            Check(r2.Duplicates == 2 && r2.Mesh.VertexCount == 500, "duplicados descartados: " + r2.Duplicates + ", vértices " + r2.Mesh.VertexCount);
            Check(r2.Mesh.Z[0] == pts[0].Z, "del par de duplicados se conserva el primero");

            // Errores de entrada
            Check(SurfThrows(() => SurfaceBuilder.Build(null, null)), "sin puntos: error");
            Check(SurfThrows(() => SurfaceBuilder.Build(new List<XYZ>(), null)), "lista vacía: error");
            Check(SurfThrows(() => SurfaceBuilder.Build(pts.Take(2).ToList(), null)), "dos puntos: error");
            Check(SurfThrows(() => SurfaceBuilder.Build(new List<XYZ> { new XYZ(1, 1, 1), new XYZ(1.0001, 1, 2), new XYZ(1, 1.0001, 3) }, new SurfaceBuildOptions { DuplicateTolerance = 0.01 })), "tres puntos que son duplicados entre sí: error");
            var line = SurfGrid(10, 1, 1, 0, 0, (x, y) => x);
            Check(SurfThrows(() => SurfaceBuilder.Build(line, null)), "puntos alineados: error");

            // Tres puntos: un triángulo
            var tri = SurfaceBuilder.Build(new List<XYZ> { new XYZ(0, 0, 1), new XYZ(4, 0, 2), new XYZ(0, 3, 3) }, null);
            Check(tri.Mesh.TriangleCount == 1 && tri.Mesh.Validate().Count == 0, "tres puntos dan un triángulo");

            // Triángulos planos: con todos a la misma cota no queda superficie
            var flatGrid = SurfGrid(6, 6, 10, 1000, 2000, (x, y) => 5);
            Check(SurfThrows(() => SurfaceBuilder.Build(flatGrid, new SurfaceBuildOptions { RemoveFlatTriangles = true })), "todo plano: error al quitar los triángulos planos");

            // Solo la mitad plana (y < 2020 a cota 5, el resto en pendiente): se quitan los planos y la malla sigue siendo válida
            var half = SurfGrid(6, 6, 10, 1000, 2000, (x, y) => y < 2025 ? 5 : 5 + (y - 2025) * 0.1 + (x - 1000) * 0.01);
            var rh = SurfaceBuilder.Build(half, new SurfaceBuildOptions { RemoveFlatTriangles = true });
            var rAll = SurfaceBuilder.Build(half, null);
            Check(rh.RemovedFlat > 0 && rh.Mesh.TriangleCount == rAll.Mesh.TriangleCount - rh.RemovedFlat, "se eliminan los triángulos planos (" + rh.RemovedFlat + ")");
            Check(rh.Mesh.Validate().Count == 0, "malla válida tras quitar los planos: " + string.Join(" | ", rh.Mesh.Validate()));

            // Longitud máxima: en una rejilla de paso 10 con diagonales (longitud 14,14) se quitan todas con máximo 12 -> error; con 15 no se quita ninguno
            var g = SurfGrid(6, 6, 10, 1000, 2000, (x, y) => x + y);
            Check(SurfThrows(() => SurfaceBuilder.Build(g, new SurfaceBuildOptions { MaxEdgeLength = 9 })), "longitud máxima menor que cualquier arista: error");
            var g15 = SurfaceBuilder.Build(g, new SurfaceBuildOptions { MaxEdgeLength = 15 });
            Check(g15.RemovedMaxEdge == 0 && g15.Mesh.TriangleCount == 50, "longitud máxima 15: no se quita ninguno (" + g15.Mesh.TriangleCount + " triángulos)");

            // Nube con un punto lejano: la longitud máxima lo deja fuera y desaparece de la malla (vértice sin triángulos)
            var far = SurfGrid(6, 6, 10, 1000, 2000, (x, y) => x + y);
            far.Add(new XYZ(2500, 2500, 7));
            var rf = SurfaceBuilder.Build(far, new SurfaceBuildOptions { MaxEdgeLength = 20 });
            Check(rf.RemovedMaxEdge > 0 && rf.Mesh.VertexCount == 36, "el punto lejano queda fuera: vértices " + rf.Mesh.VertexCount);
            Check(rf.Mesh.Validate().Count == 0, "malla válida tras la longitud máxima: " + string.Join(" | ", rf.Mesh.Validate()));
        }

        /// <summary>Oráculo de el programa de referencia: los 101 puntos de prueba_puntos dan 189 triángulos y, con longitud máxima 50, 178 (11 eliminados).</summary>
        static void TestSurfaceBuildPuntos()
        {
            var src = SupFile.Read(Pruebas25("prueba_puntos.SUP"));
            var pts = new List<XYZ>();
            for (int i = 0; i < src.VertexCount; i++) pts.Add(new XYZ(src.X[i], src.Y[i], src.Z[i]));
            Check(pts.Count == 101, "101 puntos");
            var all = SurfaceBuilder.Build(pts, null);
            Check(all.Mesh.TriangleCount == 189, "sin filtro: 189 triángulos (" + all.Mesh.TriangleCount + ")");
            var r = SurfaceBuilder.Build(pts, new SurfaceBuildOptions { MaxEdgeLength = 50 });
            Check(r.RemovedMaxEdge == 11 && r.Mesh.TriangleCount == 178, "longitud máxima 50: 11 eliminados y 178 triángulos (" + r.RemovedMaxEdge + ", " + r.Mesh.TriangleCount + ")");
            Check(r.Mesh.VertexCount == 101 && r.Mesh.Validate().Count == 0, "los 101 vértices siguen usados y la malla es válida");
            // Los mismos triángulos que los del fichero de el programa de referencia (como conjuntos de vértices por coordenadas)
            Check(SurfSameTriangles(r.Mesh.ToTin(), src), "los triángulos coinciden con los del .SUP de el programa de referencia");
        }

        /// <summary>Compara dos TIN como conjuntos de triángulos (por las coordenadas de sus vértices, sin importar el orden).</summary>
        static bool SurfSameTriangles(Tin a, Tin b)
        {
            if (a.TriangleCount != b.TriangleCount) return false;
            Func<Tin, HashSet<string>> set = t =>
            {
                var h = new HashSet<string>();
                for (int k = 0; k < t.TriangleCount; k++)
                {
                    var ks = new List<string>();
                    for (int i = 0; i < 3; i++) { int v = t.T[3 * k + i]; ks.Add(t.X[v].ToString("R") + "," + t.Y[v].ToString("R")); }
                    ks.Sort(StringComparer.Ordinal);
                    h.Add(string.Join(";", ks));
                }
                return h;
            };
            var sa = set(a); var sb = set(b);
            return sa.SetEquals(sb);
        }
    }
}
