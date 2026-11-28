using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Opciones del vaciado y de la fusión de superficies.</summary>
    public sealed class SurfaceEditOptions
    {
        /// <summary>El borde de la zona vaciada queda como línea de rotura (capa <see cref="BoundaryLayer"/>).</summary>
        public bool BoundaryAsBreakline = true;
        public string BoundaryLayer = "ROT-VACIADO";
        public int BoundaryColor = 1;
    }

    /// <summary>Superficie resultante de un vaciado o una fusión y los datos del proceso.</summary>
    public sealed class SurfaceEditResult
    {
        public TriMesh Mesh;
        public int RemovedTriangles, RemovedVertices;
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Vaciado por áreas (spec 043, RF-8): quita de una superficie lo que queda dentro o fuera de una polilínea cerrada. Los vértices del
    /// contorno se añaden sobre las aristas del terreno (a su cota) sin intercambiar diagonales, de modo que lo que se conserva no cambia.
    /// </summary>
    public static class SurfaceClip
    {
        static bool Inside(IList<XYZ> poly, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].Y > y) != (poly[j].Y > y) && x < (poly[j].X - poly[i].X) * (y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X) inside = !inside;
            return inside;
        }

        /// <summary>
        /// Quita el interior (<paramref name="removeInside"/>) o el exterior de la polilínea cerrada (solo X, Y). Lanza
        /// <see cref="SurfaceException"/> si la polilínea no es válida o no queda superficie.
        /// </summary>
        public static SurfaceEditResult Clip(TriMesh mesh, IList<XYZ> polygon, bool removeInside, SurfaceEditOptions opt)
        {
            opt = opt ?? new SurfaceEditOptions();
            if (mesh == null || mesh.TriangleCount == 0) throw new SurfaceException("No hay superficie.");
            EarthPolygon.Create(polygon, 0, null, null);                     // valida: cerrada, simple, sin vértices repetidos
            var res = new SurfaceEditResult();
            var pts = new List<XYZ>(polygon);
            if (pts.Count > 1 && Math.Abs(pts[0].X - pts[pts.Count - 1].X) < 1e-9 && Math.Abs(pts[0].Y - pts[pts.Count - 1].Y) < 1e-9) pts.RemoveAt(pts.Count - 1);
            var tin = mesh.ToTin();

            // el contorno con un vértice más en cada cruce con una arista del terreno; los puntos fuera de la superficie se avisan y se saltan
            var m = mesh.Clone();
            var ids = new List<int>();               // -1 = fuera de la superficie
            var tris = new List<int>();
            int outside = 0;
            int layer = m.LayerIndex(opt.BoundaryLayer, opt.BoundaryColor);
            for (int k = 0; k < pts.Count; k++)
            {
                var a = pts[k]; var b = pts[(k + 1) % pts.Count];
                var ts = EarthContact.TinCrossings(tin, a.X, a.Y, b.X, b.Y, tris);
                ts.Insert(0, 0);
                foreach (double t in ts)
                {
                    double x = a.X + t * (b.X - a.X), y = a.Y + t * (b.Y - a.Y), z;
                    if (!tin.TryGetZ(x, y, out z)) { ids.Add(-1); outside++; continue; }
                    bool existing;
                    ids.Add(m.InsertPoint(x, y, z, 1e-6, out existing, false));
                }
            }
            if (outside > 0) res.Warnings.Add("Atención: hay " + outside + " punto(s) de la polilínea fuera de la superficie.");
            bool any = false;
            for (int k = 0; k < ids.Count; k++)
            {
                int a = ids[k], b = ids[(k + 1) % ids.Count];
                if (a < 0 || b < 0 || a == b) continue;
                double mx = (m.X[a] + m.X[b]) / 2, my = (m.Y[a] + m.Y[b]) / 2, mz;
                if (!tin.TryGetZ(mx, my, out mz)) continue;                  // el tramo sale de la superficie
                ConstrainedTriangulator.InsertSegment(m, a, b, TriMesh.EdgeBreak, layer);
                any = true;
            }
            if (!any) throw new SurfaceException("La polilínea no cae sobre la superficie.");

            var remove = new bool[m.TriangleCount];
            for (int t = 0; t < m.TriangleCount; t++)
            {
                int a = m.V[3 * t], b = m.V[3 * t + 1], c = m.V[3 * t + 2];
                bool inside = Inside(pts, (m.X[a] + m.X[b] + m.X[c]) / 3, (m.Y[a] + m.Y[b] + m.Y[c]) / 3);
                remove[t] = removeInside ? inside : !inside;
            }
            int vBefore = m.VertexCount;
            res.RemovedTriangles = m.RemoveTriangles(t => remove[t]);
            if (m.TriangleCount == 0) throw new SurfaceException("No queda superficie: el vaciado elimina todos los triángulos.");
            m.RemoveUnusedVertices();
            m.PruneEdgeData();
            res.RemovedVertices = vBefore - m.VertexCount;
            if (!opt.BoundaryAsBreakline)
                foreach (var e in m.FlaggedEdges())
                    if (m.GetEdgeLayer(e[0], e[1]) == m.LayerIndex(opt.BoundaryLayer, opt.BoundaryColor)) { m.RemoveEdgeFlags(e[0], e[1], TriMesh.EdgeBreak); m.SetEdgeLayer(e[0], e[1], -1); }
            var errs = m.Validate(false);
            if (errs.Count > 0) throw new SurfaceException("La superficie resultante no es consistente: " + errs[0]);
            res.Mesh = m;
            return res;
        }
    }
}
