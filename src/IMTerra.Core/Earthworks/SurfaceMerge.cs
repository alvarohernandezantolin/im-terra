using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Fusión de superficies (spec 043, RF-8): incluye una superficie en otra. Se hace un vaciado de la superficie base con el contorno
    /// exterior de la que se incluye (con los vértices de ese contorno, a su cota) y se copian los triángulos de la incluida; las
    /// dos quedan unidas por los vértices del contorno. Sirve para meter una plataforma proyectada en el terreno o para rellenar con una
    /// superficie el hueco de un vaciado.
    /// </summary>
    public static class SurfaceMerge
    {
        static string Key(double x, double y) { return Math.Round(x * 1e6).ToString() + "," + Math.Round(y * 1e6).ToString(); }

        static bool Inside(IList<XYZ> poly, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].Y > y) != (poly[j].Y > y) && x < (poly[j].X - poly[i].X) * (y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X) inside = !inside;
            return inside;
        }

        /// <summary>
        /// Incluye <paramref name="include"/> en <paramref name="baseMesh"/>: lo que queda dentro del contorno exterior de la incluida se
        /// sustituye por ella. Con huecos de la base cuyo borde coincide con el contorno de la incluida (por ejemplo, tras un vaciado) las
        /// une sin más. Lanza <see cref="SurfaceException"/> si la incluida sale de la base.
        /// </summary>
        public static SurfaceEditResult Merge(TriMesh baseMesh, TriMesh include, SurfaceEditOptions opt)
        {
            opt = opt ?? new SurfaceEditOptions();
            if (baseMesh == null || baseMesh.TriangleCount == 0) throw new SurfaceException("No hay superficie base.");
            if (include == null || include.TriangleCount == 0) throw new SurfaceException("No hay superficie que incluir.");
            var res = new SurfaceEditResult();

            // contorno exterior de la incluida: el mayor de sus bucles de borde
            var loops = include.BoundaryLoops();
            if (loops.Count == 0) throw new SurfaceException("La superficie que se incluye no tiene contorno.");
            int outer = 0; double bestA = 0;
            for (int l = 0; l < loops.Count; l++)
            {
                double a2 = 0; var lp = loops[l];
                for (int i = 0; i < lp.Length; i++) { int p = lp[i], q = lp[(i + 1) % lp.Length]; a2 += include.X[p] * include.Y[q] - include.X[q] * include.Y[p]; }
                if (Math.Abs(a2) > bestA) { bestA = Math.Abs(a2); outer = l; }
            }
            var P = new List<XYZ>();
            foreach (int v in loops[outer]) P.Add(new XYZ(include.X[v], include.Y[v], include.Z[v]));
            var baseTin = baseMesh.ToTin();

            // el contorno con los cruces con aristas de la base (cota lineal sobre cada lado de la incluida)
            var dense = new List<XYZ>();
            var tris = new List<int>();
            for (int k = 0; k < P.Count; k++)
            {
                var a = P[k]; var b = P[(k + 1) % P.Count];
                dense.Add(a);
                foreach (double t in EarthContact.TinCrossings(baseTin, a.X, a.Y, b.X, b.Y, tris))
                    dense.Add(new XYZ(a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y), a.Z + t * (b.Z - a.Z)));
            }

            // 1. base: contorno como aristas, fuera lo de dentro
            var m = baseMesh.Clone();
            int layer = m.LayerIndex(opt.BoundaryLayer, opt.BoundaryColor);
            var ids = new List<int>();
            // vértices del borde de la base (huecos y contorno): un punto que coincide con uno de ellos no se inserta (no cae «dentro» de ningún triángulo)
            var border = new List<int>();
            foreach (var lp in baseMesh.BoundaryLoops()) border.AddRange(lp);
            foreach (var p in dense)
            {
                int near = -1;
                foreach (int v in border) if (Math.Abs(baseMesh.X[v] - p.X) < 1e-6 && Math.Abs(baseMesh.Y[v] - p.Y) < 1e-6) { near = v; break; }
                if (near >= 0) { ids.Add(near); continue; }
                double zb;
                bool existing;
                if (!baseTin.TryGetZ(p.X, p.Y, out zb) && !HasVertex(m, p.X, p.Y))
                    throw new SurfaceException("La superficie que se incluye sale de la base: hay vértices de su contorno fuera de ella.");
                try { ids.Add(m.InsertPoint(p.X, p.Y, p.Z, 1e-6, out existing, false)); }
                catch (SurfaceException) { throw new SurfaceException("La superficie que se incluye sale de la base: un vértice de su contorno no se puede unir a ella."); }
            }
            for (int k = 0; k < ids.Count; k++)
            {
                int a = ids[k], b = ids[(k + 1) % ids.Count];
                if (a != b) ConstrainedTriangulator.InsertSegment(m, a, b, TriMesh.EdgeBreak, layer);
            }
            var loopPts = new List<XYZ>();
            foreach (int v in ids) loopPts.Add(new XYZ(m.X[v], m.Y[v], m.Z[v]));
            var gone = new bool[m.TriangleCount];
            for (int t = 0; t < m.TriangleCount; t++)
            {
                int a = m.V[3 * t], b = m.V[3 * t + 1], c = m.V[3 * t + 2];
                gone[t] = Inside(loopPts, (m.X[a] + m.X[b] + m.X[c]) / 3, (m.Y[a] + m.Y[b] + m.Y[c]) / 3);
            }
            int vBefore = m.VertexCount;
            res.RemovedTriangles = m.RemoveTriangles(t => gone[t]);
            m.RemoveUnusedVertices();
            res.RemovedVertices = vBefore - m.VertexCount;

            // 2. incluida: los mismos vértices sobre su contorno (sobre sus aristas de borde; la cota ya es la suya)
            var inc = include.Clone();
            foreach (var p in dense)
            {
                bool existing;
                inc.InsertPoint(p.X, p.Y, p.Z, 1e-6, out existing, false);
            }

            // 3. unión por coordenadas
            var index = new Dictionary<string, int>();
            var xs = new List<double>(); var ys = new List<double>(); var zs = new List<double>();
            for (int v = 0; v < m.VertexCount; v++) { index[Key(m.X[v], m.Y[v])] = v; xs.Add(m.X[v]); ys.Add(m.Y[v]); zs.Add(m.Z[v]); }
            var map = new int[inc.VertexCount];
            for (int v = 0; v < inc.VertexCount; v++)
            {
                int ex;
                if (index.TryGetValue(Key(inc.X[v], inc.Y[v]), out ex)) map[v] = ex;
                else { map[v] = xs.Count; index[Key(inc.X[v], inc.Y[v])] = xs.Count; xs.Add(inc.X[v]); ys.Add(inc.Y[v]); zs.Add(inc.Z[v]); }
            }
            var all = new List<int>();
            for (int t = 0; t < m.TriangleCount; t++) { all.Add(m.V[3 * t]); all.Add(m.V[3 * t + 1]); all.Add(m.V[3 * t + 2]); }
            for (int t = 0; t < inc.TriangleCount; t++) { all.Add(map[inc.V[3 * t]]); all.Add(map[inc.V[3 * t + 1]]); all.Add(map[inc.V[3 * t + 2]]); }
            var final = TriMesh.FromTriangles(xs.ToArray(), ys.ToArray(), zs.ToArray(), all.ToArray());
            foreach (var l in m.Layers) final.Layers.Add(new BreakLayer { Name = l.Name, Color = l.Color });
            foreach (var e in m.FlaggedEdges())
            {
                final.AddEdgeFlags(e[0], e[1], e[2]);
                int ly = m.GetEdgeLayer(e[0], e[1]);
                if (ly >= 0) final.SetEdgeLayer(e[0], e[1], ly);
            }
            inc.ClearEdgeFlagBits(TriMesh.EdgeContour | TriMesh.EdgeIsland);
            foreach (var e in inc.FlaggedEdges())
            {
                int a = map[e[0]], b = map[e[1]];
                final.AddEdgeFlags(a, b, e[2]);
                int ly = inc.GetEdgeLayer(e[0], e[1]);
                if (ly >= 0) final.SetEdgeLayer(a, b, final.LayerIndex(inc.Layers[ly].Name, inc.Layers[ly].Color));
            }
            if (!opt.BoundaryAsBreakline)
            {
                int bl = final.LayerIndex(opt.BoundaryLayer, opt.BoundaryColor);
                foreach (var e in final.FlaggedEdges())
                    if (final.GetEdgeLayer(e[0], e[1]) == bl) { final.RemoveEdgeFlags(e[0], e[1], TriMesh.EdgeBreak); final.SetEdgeLayer(e[0], e[1], -1); }
            }
            var errs = final.Validate(false);
            if (errs.Count > 0) throw new SurfaceException("La superficie fundida no es consistente: " + errs[0]);
            res.Mesh = final;
            return res;
        }

        static bool HasVertex(TriMesh m, double x, double y)
        {
            for (int v = 0; v < m.VertexCount; v++) if (Math.Abs(m.X[v] - x) < 1e-6 && Math.Abs(m.Y[v] - y) < 1e-6) return true;
            return false;
        }
    }
}
