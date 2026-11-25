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
        /// <summary>
        /// La longitud máxima solo descarta triángulos <b>exteriores</b> (los del borde de la malla, y de forma repetida los que quedan al
        /// descubierto), como indica el programa de referencia; si es falso se descartan todos los triángulos con una arista larga, también los interiores.
        /// </summary>
        public bool MaxEdgeExteriorOnly = true;
        /// <summary>Longitud mínima: de dos puntos a menos de esta distancia se descarta el posterior (0 = sin filtro).</summary>
        public double MinEdgeLength = 0;
        /// <summary>Limitar los puntos a una ventana rectangular (los límites se incluyen).</summary>
        public bool UseWindow;
        public double WindowMinX, WindowMinY, WindowMaxX, WindowMaxY;
        /// <summary>Descartar los puntos de cota cero (siempre se avisa de ellos).</summary>
        public bool IgnoreZeroZPoints;
        /// <summary>Se eliminan los triángulos con los tres vértices a la misma cota.</summary>
        public bool RemoveFlatTriangles = false;
        /// <summary>Líneas de rotura: cada segmento será una arista de la superficie (triangulación de Delaunay restringida).</summary>
        public IList<SurfaceBreakline> Breaklines;
        /// <summary>Línea de contorno (polilínea cerrada): se descartan los triángulos que quedan fuera. Solo se admite una.</summary>
        public IList<SurfaceBreakline> Contours;
        /// <summary>Islas (polilíneas cerradas): se descartan los triángulos que quedan dentro. Las que se tocan o se solapan se tratan como una.</summary>
        public IList<SurfaceBreakline> Islands;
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
        /// <summary>Puntos descartados por la longitud mínima (demasiado cerca de otro).</summary>
        public int RemovedMinLength;
        /// <summary>Puntos descartados por quedar fuera de la ventana.</summary>
        public int OutsideWindow;
        /// <summary>Puntos de cota cero (descartados si se pidió ignorarlos).</summary>
        public int ZeroZPoints;
        /// <summary>Triángulos eliminados por quedar fuera del contorno.</summary>
        public int RemovedOutsideContour;
        /// <summary>Triángulos eliminados por quedar dentro de una isla.</summary>
        public int RemovedInIslands;
        /// <summary>Posiciones (con cota) de los cruces entre roturas en los que se insertó un vértice.</summary>
        public List<XYZ> Crossings = new List<XYZ>();
        /// <summary>Segmentos de rotura, contorno e islas forzados como aristas (tras dividir por cruces).</summary>
        public int BreakSegments;
        /// <summary>Segmentos de rotura descartados por no apoyarse en puntos (cuando no se incluyen los vértices de las roturas).</summary>
        public int UnsupportedSegments;
        /// <summary>Avisos para el usuario (en castellano).</summary>
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Crea la superficie triangulada: triangulación de Delaunay de los puntos, roturas, contorno e islas como aristas forzadas y,
    /// según las opciones, filtros de triángulos. Devuelve una <see cref="TriMesh"/> con vecinos. Los errores de entrada lanzan
    /// <see cref="SurfaceException"/> sin resultado parcial.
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
            double tol = Math.Max(opt.DuplicateTolerance, 1e-6);

            // Contorno e islas: se validan y se tratan como líneas de otro tipo
            var lines = new List<SurfaceBreakline>();
            if (opt.Breaklines != null) foreach (var l in opt.Breaklines) if (l != null) lines.Add(l);
            var contourPoly = CollectBoundary(opt.Contours, TriMesh.EdgeContour, tol, lines, "contorno");
            if (contourPoly.Count > 1)
                throw new SurfaceException("Hay " + contourPoly.Count + " líneas de contorno. Deje una sola polilínea cerrada como contorno.");
            int firstIsland = lines.Count;
            var islandPoly = CollectBoundary(opt.Islands, TriMesh.EdgeIsland, tol, lines, "isla");
            ColorIslands(islandPoly, lines, firstIsland, tol);
            bool hasContour = contourPoly.Count == 1;
            bool hasRegions = hasContour || islandPoly.Count > 0;

            // Duplicados en planta (primero gana)
            var uniq = new List<XYZ>(points.Count);
            var seen = new HashSet<CellKey>();
            foreach (var p in points)
            {
                if (double.IsNaN(p.X) || double.IsNaN(p.Y) || double.IsNaN(p.Z) || double.IsInfinity(p.X) || double.IsInfinity(p.Y)) continue;
                if (opt.UseWindow && (p.X < opt.WindowMinX || p.X > opt.WindowMaxX || p.Y < opt.WindowMinY || p.Y > opt.WindowMaxY)) { res.OutsideWindow++; continue; }
                if (p.Z == 0) { res.ZeroZPoints++; if (opt.IgnoreZeroZPoints) continue; }
                if (!seen.Add(new CellKey((long)Math.Round(p.X / tol), (long)Math.Round(p.Y / tol)))) { res.Duplicates++; continue; }
                uniq.Add(p);
            }
            if (opt.MinEdgeLength > 0) uniq = MinDistance(uniq, opt.MinEdgeLength, out res.RemovedMinLength);
            if (uniq.Count < 3) throw new SurfaceException("Se necesitan al menos 3 puntos distintos para crear la superficie.");
            Report(progress, 0.05);

            // Líneas: vértices con cota, cruces resueltos y vértices que se añaden a la nube
            var all = new List<XYZ>(uniq);
            var segs = new List<int[]>();   // (vértice A, vértice B, capa o -1, indicadores) con índices de la nube "all"
            var layers = new List<BreakLayer>();
            var unsupported = new HashSet<int>();   // vértices de contorno o isla fuera de la nube de puntos
            if (lines.Count > 0)
            {
                var bd = BreaklineSet.Normalize(uniq, lines, tol, opt.SnapDistance);
                res.Warnings.AddRange(bd.Warnings);
                foreach (int ln in bd.LinesWithoutPoints)
                    res.Warnings.Add("La línea de rotura n.º " + ln + " no se apoya en ningún punto topográfico.");
                if (!opt.IncludeBreaklineVertices)
                {
                    var keep = new List<BreakSegment>();
                    foreach (var sg in bd.Segments)
                    {
                        bool supported = bd.Vertices[sg.A].PointIndex >= 0 && bd.Vertices[sg.B].PointIndex >= 0;
                        if (supported || sg.Flags != TriMesh.EdgeBreak) keep.Add(sg); else res.UnsupportedSegments++;
                    }
                    bd.Segments = keep;
                    if (res.UnsupportedSegments > 0)
                        res.Warnings.Add(res.UnsupportedSegments + " segmento(s) de rotura no se apoyan en puntos y no se han usado.");
                }
                int nWarn = bd.Warnings.Count;
                BreaklineCrossings.Resolve(bd, tol);
                for (int w = nWarn; w < bd.Warnings.Count; w++) res.Warnings.Add(bd.Warnings[w]);
                res.Crossings.AddRange(bd.Crossings);

                // Los vértices de contorno o isla sin cota ni punto toman la cota de la superficie de los puntos
                var vflags = new int[bd.Vertices.Count];
                foreach (var sg in bd.Segments) { vflags[sg.A] |= sg.Flags; vflags[sg.B] |= sg.Flags; }
                Tin pointsTin = null;
                int outsideCloud = 0;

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
                            else
                            {
                                double z = v.HasZ ? v.Z : 0;
                                if (!v.HasZ && (vflags[bv] & TriMesh.EdgeBreak) == 0)
                                {
                                    if (pointsTin == null) pointsTin = PointsTin(uniq);
                                    double zi;
                                    if (pointsTin != null && pointsTin.TryGetZ(v.X, v.Y, out zi)) z = zi;
                                    else { outsideCloud++; unsupported.Add(all.Count); }
                                }
                                meshIndex[bv] = all.Count;
                                all.Add(new XYZ(v.X, v.Y, z));
                            }
                        }
                        ends[e] = meshIndex[bv];
                    }
                    int li = -1;
                    if (sg.Layer != null && !layerIndex.TryGetValue(sg.Layer, out li)) { li = layers.Count; layerIndex[sg.Layer] = li; layers.Add(new BreakLayer { Name = sg.Layer, Color = sg.Color }); }
                    segs.Add(new[] { ends[0], ends[1], li, sg.Flags });
                }
                if (outsideCloud > 0)
                    res.Warnings.Add(outsideCloud + " vértice(s) del contorno o de las islas quedan fuera de la nube de puntos: se descartan los triángulos que los usan.");
            }
            if (hasContour && opt.Breaklines != null)
            {
                int k = 0;
                foreach (var bl in opt.Breaklines)
                {
                    k++;
                    if (bl == null || bl.Points == null || bl.Points.Count == 0) continue;
                    bool anyInside = false;
                    foreach (var bp in bl.Points) if (PointInPolygon(contourPoly[0], bp.X, bp.Y)) { anyInside = true; break; }
                    if (!anyInside) res.Warnings.Add("La línea de rotura n.º " + k + " queda fuera del contorno y no se usa.");
                }
            }
            if (res.ZeroZPoints > 0)
                res.Warnings.Add(res.ZeroZPoints + " punto(s) de cota 0" + (opt.IgnoreZeroZPoints ? " descartado(s)." : ": revise que no sean puntos sin cota."));
            if (hasContour && islandPoly.Count > 0)
                foreach (var isl in islandPoly)
                    if (!PointInPolygon(contourPoly[0], isl[0].X, isl[0].Y))
                        res.Warnings.Add("Una isla (junto a " + F(isl[0].X) + "; " + F(isl[0].Y) + ") queda fuera del contorno: no afecta a la superficie.");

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
            var x = new double[all.Count]; var y = new double[all.Count]; var z2 = new double[all.Count];
            for (int i = 0; i < all.Count; i++) { x[i] = all[i].X; y[i] = all[i].Y; z2[i] = all[i].Z; }
            var mesh = TriMesh.FromTriangles(x, y, z2, d.Triangles);
            foreach (var l in layers) mesh.Layers.Add(l);
            Report(progress, 0.6);
            for (int k = 0; k < segs.Count; k++)
            {
                var sg = segs[k];
                if (sg[0] == sg[1]) continue;
                ConstrainedTriangulator.InsertSegment(mesh, sg[0], sg[1], sg[3], sg[2]);
                res.BreakSegments++;
                if ((k & 15) == 0) Report(progress, 0.6 + 0.35 * k / segs.Count);
            }
            Report(progress, 0.95);

            // Contorno e islas: se descartan los triángulos de fuera del contorno y de dentro de las islas
            if (hasRegions)
            {
                int outside, inIslands;
                SurfaceRegions.Remove(mesh, hasContour, unsupported, out outside, out inIslands);
                res.RemovedOutsideContour = outside; res.RemovedInIslands = inIslands;
                if (mesh.TriangleCount == 0)
                    throw new SurfaceException(hasContour ? "El contorno deja fuera todos los puntos: no queda ningún triángulo." : "Las islas cubren toda la superficie: no queda ningún triángulo.");
            }

            // Filtros de triángulos
            if (opt.MaxEdgeLength > 0)
                res.RemovedMaxEdge = RemoveLongTriangles(mesh, opt.MaxEdgeLength, opt.MaxEdgeExteriorOnly);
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

        /// <summary>
        /// Valida contorno o islas (polilíneas cerradas de al menos 3 vértices), las añade a <paramref name="lines"/> como líneas de ese tipo
        /// y devuelve sus polígonos (vértices sin repetir el primero).
        /// </summary>
        static List<List<XYZ>> CollectBoundary(IList<SurfaceBreakline> src, int kind, double tol, List<SurfaceBreakline> lines, string what)
        {
            var polys = new List<List<XYZ>>();
            if (src == null) return polys;
            int n = 0;
            foreach (var l in src)
            {
                if (l == null || l.Points == null || l.Points.Count == 0) continue;
                n++;
                var pts = new List<XYZ>();
                foreach (var p in l.Points)
                {
                    if (double.IsNaN(p.X) || double.IsNaN(p.Y)) continue;
                    if (pts.Count > 0 && Dist2(pts[pts.Count - 1], p) <= tol * tol) continue;
                    pts.Add(p);
                }
                bool closedByPoints = pts.Count > 3 && Dist2(pts[0], pts[pts.Count - 1]) <= tol * tol;
                if (closedByPoints) pts.RemoveAt(pts.Count - 1);
                if (!l.Closed && !closedByPoints)
                    throw new SurfaceException(kind == TriMesh.EdgeContour ? "El contorno debe ser una polilínea cerrada." : "Las islas deben ser polilíneas cerradas (la isla " + n + " no lo es).");
                if (pts.Count < 3)
                    throw new SurfaceException(kind == TriMesh.EdgeContour ? "El contorno necesita al menos 3 vértices distintos." : "La isla " + n + " necesita al menos 3 vértices distintos.");
                polys.Add(pts);
                var nl = new SurfaceBreakline { Closed = true, Kind = kind, Layer = null, Color = l.Color };
                foreach (var p in pts) nl.Points.Add(new XYZ(p.X, p.Y, p.Z));
                lines.Add(nl);
            }
            return polys;
        }

        /// <summary>
        /// Asigna a cada isla un color (indicador) distinto del de las islas cuya caja envolvente se solapa con la suya, para que las islas
        /// que se tocan o se solapan se traten como una sola (unión).
        /// </summary>
        static void ColorIslands(List<List<XYZ>> polys, List<SurfaceBreakline> lines, int first, double tol)
        {
            int n = polys.Count;
            var minX = new double[n]; var maxX = new double[n]; var minY = new double[n]; var maxY = new double[n];
            for (int i = 0; i < n; i++)
            {
                minX[i] = double.MaxValue; minY[i] = double.MaxValue; maxX[i] = double.MinValue; maxY[i] = double.MinValue;
                foreach (var p in polys[i])
                {
                    minX[i] = Math.Min(minX[i], p.X); maxX[i] = Math.Max(maxX[i], p.X);
                    minY[i] = Math.Min(minY[i], p.Y); maxY[i] = Math.Max(maxY[i], p.Y);
                }
            }
            var color = new int[n];
            for (int i = 0; i < n; i++)
            {
                var used = new bool[SurfaceRegions.MaxIslandColors];
                for (int j = 0; j < i; j++)
                    if (minX[j] <= maxX[i] + tol && maxX[j] >= minX[i] - tol && minY[j] <= maxY[i] + tol && maxY[j] >= minY[i] - tol) used[color[j]] = true;
                int c = 0;
                while (c < used.Length - 1 && used[c]) c++;
                color[i] = c;
                lines[first + i].Kind = SurfaceRegions.IslandKind(c);
            }
        }

        /// <summary>Superficie de los puntos solos, para dar cota a los vértices del contorno o de las islas que no la tienen.</summary>
        static Tin PointsTin(List<XYZ> pts)
        {
            double ox = 0, oy = 0;
            foreach (var p in pts) { ox += p.X; oy += p.Y; }
            ox /= pts.Count; oy /= pts.Count;
            var coords = new double[pts.Count * 2];
            for (int i = 0; i < pts.Count; i++) { coords[2 * i] = pts[i].X - ox; coords[2 * i + 1] = pts[i].Y - oy; }
            Delaunator d;
            try { d = new Delaunator(coords); } catch (InvalidOperationException) { return null; }
            if (d.Triangles == null || d.Triangles.Length < 3) return null;
            var x = new double[pts.Count]; var y = new double[pts.Count]; var z = new double[pts.Count];
            for (int i = 0; i < pts.Count; i++) { x[i] = pts[i].X; y[i] = pts[i].Y; z[i] = pts[i].Z; }
            return new Tin(x, y, z, (int[])d.Triangles.Clone());
        }

        /// <summary>Punto dentro de un polígono (regla par-impar).</summary>
        static bool PointInPolygon(List<XYZ> poly, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if ((poly[i].Y > y) != (poly[j].Y > y) &&
                    x < (poly[j].X - poly[i].X) * (y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X)
                    inside = !inside;
            }
            return inside;
        }

        static double Dist2(XYZ a, XYZ b)
        {
            double dx = a.X - b.X, dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }

        static string F(double v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }

        struct CellKey : IEquatable<CellKey>
        {
            readonly long _x, _y;
            public CellKey(long x, long y) { _x = x; _y = y; }
            public bool Equals(CellKey o) { return _x == o._x && _y == o._y; }
            public override bool Equals(object o) { return o is CellKey && Equals((CellKey)o); }
            public override int GetHashCode() { return unchecked((int)(_x * 73856093L ^ _y * 19349663L)); }
        }

        /// <summary>Quita los puntos que quedan a menos de <paramref name="minDist"/> de otro punto ya aceptado (se conserva el primero).</summary>
        static List<XYZ> MinDistance(List<XYZ> pts, double minDist, out int removed)
        {
            removed = 0;
            var kept = new List<XYZ>(pts.Count);
            var grid = new Dictionary<CellKey, List<int>>();
            double d2 = minDist * minDist;
            foreach (var p in pts)
            {
                long cx = (long)Math.Floor(p.X / minDist), cy = (long)Math.Floor(p.Y / minDist);
                bool close = false;
                for (long dx = -1; dx <= 1 && !close; dx++)
                    for (long dy = -1; dy <= 1 && !close; dy++)
                    {
                        List<int> l;
                        if (!grid.TryGetValue(new CellKey(cx + dx, cy + dy), out l)) continue;
                        foreach (int i in l)
                            if (Dist2(kept[i], p) < d2) { close = true; break; }
                    }
                if (close) { removed++; continue; }
                List<int> cell;
                var key = new CellKey(cx, cy);
                if (!grid.TryGetValue(key, out cell)) grid[key] = cell = new List<int>();
                cell.Add(kept.Count);
                kept.Add(p);
            }
            return kept;
        }

        /// <summary>
        /// Quita los triángulos con alguna arista más larga que <paramref name="max"/>. Con <paramref name="exteriorOnly"/> solo los
        /// exteriores: se parte de los del borde de la malla y, al quitar uno, sus vecinos pasan a ser exteriores.
        /// </summary>
        static int RemoveLongTriangles(TriMesh mesh, double max, bool exteriorOnly)
        {
            double max2 = max * max;
            int nt = mesh.TriangleCount;
            var isLong = new bool[nt];
            for (int t = 0; t < nt; t++)
                isLong[t] = D2(mesh, mesh.V[3 * t], mesh.V[3 * t + 1]) > max2 || D2(mesh, mesh.V[3 * t + 1], mesh.V[3 * t + 2]) > max2 ||
                            D2(mesh, mesh.V[3 * t + 2], mesh.V[3 * t]) > max2;
            if (!exteriorOnly) return mesh.RemoveTriangles(t => isLong[t]);

            var remove = new bool[nt];
            var queue = new Queue<int>();
            for (int t = 0; t < nt; t++)
                if (mesh.N[3 * t] < 0 || mesh.N[3 * t + 1] < 0 || mesh.N[3 * t + 2] < 0) queue.Enqueue(t);
            while (queue.Count > 0)
            {
                int t = queue.Dequeue();
                if (remove[t] || !isLong[t]) continue;
                remove[t] = true;
                for (int i = 0; i < 3; i++)
                {
                    int s = mesh.N[3 * t + i];
                    if (s >= 0 && !remove[s]) queue.Enqueue(s);
                }
            }
            return mesh.RemoveTriangles(t => remove[t]);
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
