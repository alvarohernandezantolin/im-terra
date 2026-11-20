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
        /// <summary>Líneas de rotura: cada segmento será una arista de la superficie (triangulación de Delaunay restringida).</summary>
        public IList<SurfaceBreakline> Breaklines;
        /// <summary>Distancia máxima a la que un vértice de rotura toma la cota de un punto topográfico coincidente (0,001 m).</summary>
        public double SnapDistance = 0.001;
        /// <summary>Usar los vértices de las roturas como vértices de la triangulación (si no, solo valen los que coinciden con puntos).</summary>
        public bool IncludeBreaklineVertices = true;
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
        /// <summary>Posiciones (con cota) de los cruces entre roturas en los que se insertó un vértice.</summary>
        public List<XYZ> Crossings = new List<XYZ>();
        /// <summary>Segmentos de rotura forzados como aristas (tras dividir por cruces).</summary>
        public int BreakSegments;
        /// <summary>Segmentos de rotura descartados por no apoyarse en puntos (cuando no se incluyen los vértices de las roturas).</summary>
        public int UnsupportedSegments;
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
            return Build(points, opt, null);
        }

        /// <summary>
        /// Como <see cref="Build(IList{XYZ}, SurfaceBuildOptions)"/> con progreso: <paramref name="progress"/> recibe valores crecientes de
        /// 0 a 1 y, si devuelve falso, se cancela con <see cref="SurfaceException"/> (<see cref="SurfaceException.Cancelled"/>) sin resultado parcial.
        /// </summary>
        public static SurfaceBuildResult Build(IList<XYZ> points, SurfaceBuildOptions opt, Func<double, bool> progress)
        {
            Report(progress, 0);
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
            Report(progress, 0.05);

            // Líneas de rotura: vértices con cota, cruces resueltos y vértices de rotura que se añaden a la nube
            var all = new List<XYZ>(uniq);
            var segs = new List<int[]>();   // (vértice A, vértice B, capa) con índices de la nube "all"
            var layers = new List<BreakLayer>();
            if (opt.Breaklines != null && opt.Breaklines.Count > 0)
            {
                var bd = BreaklineSet.Normalize(uniq, opt.Breaklines, tol, opt.SnapDistance);
                res.Warnings.AddRange(bd.Warnings);
                if (!opt.IncludeBreaklineVertices)
                {
                    var keep = new List<BreakSegment>();
                    foreach (var sg in bd.Segments)
                    {
                        if (bd.Vertices[sg.A].PointIndex >= 0 && bd.Vertices[sg.B].PointIndex >= 0) keep.Add(sg); else res.UnsupportedSegments++;
                    }
                    bd.Segments = keep;
                    if (res.UnsupportedSegments > 0)
                        res.Warnings.Add(res.UnsupportedSegments + " segmento(s) de rotura no se apoyan en puntos y no se han usado.");
                }
                int nWarn = bd.Warnings.Count;
                BreaklineCrossings.Resolve(bd, tol);
                for (int w = nWarn; w < bd.Warnings.Count; w++) res.Warnings.Add(bd.Warnings[w]);
                res.Crossings.AddRange(bd.Crossings);
                var meshIndex = new int[bd.Vertices.Count];
                for (int i = 0; i < meshIndex.Length; i++) meshIndex[i] = -1;
                var layerIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var sg in bd.Segments)
                {
                    int[] ends = new int[2];
                    for (int e = 0; e < 2; e++)
                    {
                        int bv = e == 0 ? sg.A : sg.B;
                        if (meshIndex[bv] < 0)
                        {
                            var v = bd.Vertices[bv];
                            if (v.PointIndex >= 0) meshIndex[bv] = v.PointIndex;
                            else { meshIndex[bv] = all.Count; all.Add(new XYZ(v.X, v.Y, v.HasZ ? v.Z : 0)); }
                        }
                        ends[e] = meshIndex[bv];
                    }
                    int li;
                    if (!layerIndex.TryGetValue(sg.Layer, out li)) { li = layers.Count; layerIndex[sg.Layer] = li; layers.Add(new BreakLayer { Name = sg.Layer, Color = sg.Color }); }
                    segs.Add(new[] { ends[0], ends[1], li });
                }
            }

            Report(progress, 0.1);
            // Traslado al centro para conservar precisión con coordenadas UTM grandes
            double ox = 0, oy = 0;
            foreach (var p in all) { ox += p.X; oy += p.Y; }
            ox /= all.Count; oy /= all.Count;
            var coords = new double[all.Count * 2];
            for (int i = 0; i < all.Count; i++) { coords[2 * i] = all[i].X - ox; coords[2 * i + 1] = all[i].Y - oy; }
            Delaunator d;
            try { d = new Delaunator(coords); }
            catch (InvalidOperationException) { throw new SurfaceException("Los puntos están alineados: no se puede crear una superficie."); }
            if (d.Triangles == null || d.Triangles.Length < 3)
                throw new SurfaceException("Los puntos están alineados: no se puede crear una superficie.");

            Report(progress, 0.5);
            var x = new double[all.Count]; var y = new double[all.Count]; var z = new double[all.Count];
            for (int i = 0; i < all.Count; i++) { x[i] = all[i].X; y[i] = all[i].Y; z[i] = all[i].Z; }
            var mesh = TriMesh.FromTriangles(x, y, z, d.Triangles);
            foreach (var l in layers) mesh.Layers.Add(l);
            Report(progress, 0.6);
            for (int k = 0; k < segs.Count; k++)
            {
                var sg = segs[k];
                if (sg[0] == sg[1]) continue;
                ConstrainedTriangulator.InsertSegment(mesh, sg[0], sg[1], TriMesh.EdgeBreak, sg[2]);
                res.BreakSegments++;
                if ((k & 15) == 0) Report(progress, 0.6 + 0.35 * k / segs.Count);
            }
            Report(progress, 0.95);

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
            mesh.PruneEdgeData();
            res.Mesh = mesh;
            Report(progress, 1.0);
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

        static void Report(Func<double, bool> progress, double f)
        {
            if (progress != null && !progress(Math.Min(1.0, Math.Max(0.0, f)))) throw new SurfaceException("Creación de la superficie cancelada.", true);
        }

        static double D2(TriMesh m, int a, int b)
        {
            double dx = m.X[a] - m.X[b], dy = m.Y[a] - m.Y[b];
            return dx * dx + dy * dy;
        }
    }
}
