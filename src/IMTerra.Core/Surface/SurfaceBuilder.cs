using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Opciones de la creación de una superficie triangulada (spec 005).</summary>
    public class SurfaceBuildOptions
    {
        /// <summary>Dos puntos a menos de esta distancia (en planta) se consideran el mismo; se conserva el primero. Mínimo 1e-6.</summary>
        public double DuplicateTolerance = 0.001;
        /// <summary>Se eliminan los triángulos con alguna arista más larga que este valor (0 = sin filtro).</summary>
        public double MaxEdgeLength = 0;
        /// <summary>Se eliminan los triángulos con los tres vértices a la misma cota.</summary>
        public bool RemoveFlatTriangles = false;
    }

    /// <summary>Resultado de la creación de una superficie: la malla y los contadores y avisos del proceso.</summary>
    public class SurfaceBuildResult
    {
        public TriMesh Mesh;
        /// <summary>Puntos descartados por coincidir en planta con otro.</summary>
        public int Duplicates;
        /// <summary>Triángulos eliminados por la longitud máxima de arista.</summary>
        public int RemovedMaxEdge;
        /// <summary>Triángulos eliminados por tener los tres vértices a la misma cota.</summary>
        public int RemovedFlat;
        /// <summary>Avisos para el usuario (en castellano).</summary>
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Crea la superficie triangulada: triangulación de Delaunay de los puntos y, según las opciones, filtros de triángulos.
    /// Devuelve una <see cref="TriMesh"/> con vecinos. Los errores de entrada lanzan <see cref="SurfaceException"/> sin resultado parcial.
    /// </summary>
    public static class SurfaceBuilder
    {
        /// <summary>Triangula una nube de puntos (se ignoran los puntos con coordenadas no válidas).</summary>
        public static SurfaceBuildResult Build(IList<XYZ> points, SurfaceBuildOptions opt)
        {
            opt = opt ?? new SurfaceBuildOptions();
            if (points == null) throw new SurfaceException("No hay puntos para crear la superficie.");
            var res = new SurfaceBuildResult();

            // Duplicados en planta (primero gana)
            var uniq = new List<XYZ>(points.Count);
            var seen = new HashSet<CellKey>();
            double tol = Math.Max(opt.DuplicateTolerance, 1e-6);
            foreach (var p in points)
            {
                if (double.IsNaN(p.X) || double.IsNaN(p.Y) || double.IsNaN(p.Z) || double.IsInfinity(p.X) || double.IsInfinity(p.Y)) continue;
                if (!seen.Add(new CellKey((long)Math.Round(p.X / tol), (long)Math.Round(p.Y / tol)))) { res.Duplicates++; continue; }
                uniq.Add(p);
            }
            if (uniq.Count < 3) throw new SurfaceException("Se necesitan al menos 3 puntos distintos para crear la superficie.");

            // Traslado al centro para conservar precisión con coordenadas UTM grandes
            double ox = 0, oy = 0;
            foreach (var p in uniq) { ox += p.X; oy += p.Y; }
            ox /= uniq.Count; oy /= uniq.Count;
            var coords = new double[uniq.Count * 2];
            for (int i = 0; i < uniq.Count; i++) { coords[2 * i] = uniq[i].X - ox; coords[2 * i + 1] = uniq[i].Y - oy; }
            Delaunator d;
            try { d = new Delaunator(coords); }
            catch (InvalidOperationException) { throw new SurfaceException("Los puntos están alineados: no se puede crear una superficie."); }
            if (d.Triangles == null || d.Triangles.Length < 3)
                throw new SurfaceException("Los puntos están alineados: no se puede crear una superficie.");

            var x = new double[uniq.Count]; var y = new double[uniq.Count]; var z = new double[uniq.Count];
            for (int i = 0; i < uniq.Count; i++) { x[i] = uniq[i].X; y[i] = uniq[i].Y; z[i] = uniq[i].Z; }
            var mesh = TriMesh.FromTriangles(x, y, z, d.Triangles);

            // Filtros de triángulos
            if (opt.MaxEdgeLength > 0)
            {
                double max2 = opt.MaxEdgeLength * opt.MaxEdgeLength;
                res.RemovedMaxEdge = mesh.RemoveTriangles(t =>
                    D2(mesh, mesh.V[3 * t], mesh.V[3 * t + 1]) > max2 || D2(mesh, mesh.V[3 * t + 1], mesh.V[3 * t + 2]) > max2 ||
                    D2(mesh, mesh.V[3 * t + 2], mesh.V[3 * t]) > max2);
            }
            if (opt.RemoveFlatTriangles)
                res.RemovedFlat = mesh.RemoveTriangles(t =>
                    mesh.Z[mesh.V[3 * t]] == mesh.Z[mesh.V[3 * t + 1]] && mesh.Z[mesh.V[3 * t + 1]] == mesh.Z[mesh.V[3 * t + 2]]);
            if (mesh.TriangleCount == 0) throw new SurfaceException("Los filtros han eliminado todos los triángulos.");
            mesh.RemoveUnusedVertices();
            res.Mesh = mesh;
            return res;
        }

        struct CellKey : IEquatable<CellKey>
        {
            readonly long _x, _y;
            public CellKey(long x, long y) { _x = x; _y = y; }
            public bool Equals(CellKey o) { return _x == o._x && _y == o._y; }
            public override bool Equals(object o) { return o is CellKey && Equals((CellKey)o); }
            public override int GetHashCode() { return unchecked((int)(_x * 73856093L ^ _y * 19349663L)); }
        }

        static double D2(TriMesh m, int a, int b)
        {
            double dx = m.X[a] - m.X[b], dy = m.Y[a] - m.Y[b];
            return dx * dx + dy * dy;
        }
    }
}
