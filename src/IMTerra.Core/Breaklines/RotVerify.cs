using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Clase de error de una línea de rotura (cada una va a su capa de errores).</summary>
    public enum RotErrorKind { LooseVertex, PointOnLine, Crossing, Elevation, Segment }

    /// <summary>Un error: dónde se marca. El radio solo lo trae el segmento sin incluir; en las demás clases lo da la opción de marcas.</summary>
    public sealed class RotMark
    {
        public RotErrorKind Kind;
        public double X, Y, Z, Radius;
    }

    /// <summary>Qué se verifica y con qué tolerancias (spec 051 RF-1).</summary>
    public sealed class RotVerifyOptions
    {
        public bool LooseVertices = true;
        public bool PointsOnLine = true;
        public bool Crossings = true;
        public bool Elevations = false;
        public bool Segments = false;
        /// <summary>Distancia máxima en planta de un punto a un tramo para que se diga que está en la línea.</summary>
        public double LineTolerance = 0.001;
        /// <summary>Distancia máxima en planta entre un vértice y un punto para que coincidan (P-3).</summary>
        public double VertexTolerance = 0.001;
        /// <summary>Diferencia de cota a partir de la cual se marca un vértice (D-2).</summary>
        public double ElevationTolerance = 0.001;
    }

    public sealed class RotVerifyResult
    {
        public List<RotMark> Marks = new List<RotMark>();
        /// <summary>Polilíneas y tramos revisados.</summary>
        public int Polylines, SegmentsChecked;
        /// <summary>Un mensaje por clase con errores (o «No se han encontrado errores»), con los textos de el programa de referencia.</summary>
        public List<string> Messages = new List<string>();
        public List<string> Warnings = new List<string>();

        public int Count(RotErrorKind kind) { return Marks.Count(m => m.Kind == kind); }
    }

    /// <summary>
    /// Verificar líneas de rotura (spec 051 RF-2 a RF-8): vértices sueltos, puntos en línea, cruces, cotas distintas y segmentos sin incluir en la superficie.
    /// Todo en planta y con rejillas, para que 20 000 tramos no se comparen todos con todos (RNF-4).
    /// </summary>
    public static class RotVerify
    {
        public static RotVerifyResult Run(IList<RotLine> lines, IList<PointRecord> points, RotVerifyOptions o, TriMesh mesh)
        {
            var res = new RotVerifyResult();
            var work = lines.Where(l => l.Pts.Count >= 2).ToList();
            res.Polylines = work.Count;
            res.SegmentsChecked = work.Sum(l => Segments(l));
            if (points.Count == 0 && (o.LooseVertices || o.PointsOnLine || o.Elevations))
                res.Warnings.Add("No hay puntos en el dibujo: todos los vértices se darán por sueltos.");

            if (o.LooseVertices || o.Elevations) VerticesAgainstPoints(work, points, o, res);
            if (o.PointsOnLine) PointsOnLines(work, points, o, res);
            if (o.Crossings) Crossings(work, o, res);
            if (o.Segments)
            {
                if (mesh == null) res.Warnings.Add("Sin superficie triangulada no se pueden buscar segmentos sin incluir.");
                else MissingSegments(work, mesh, o, res);
            }

            Message(res, o.PointsOnLine, RotErrorKind.PointOnLine, "{0} puntos en línea");
            Message(res, o.LooseVertices, RotErrorKind.LooseVertex, "{0} vértices erróneos");
            Message(res, o.Elevations, RotErrorKind.Elevation, "{0} vértices con cota distinta a la de su punto");
            Message(res, o.Crossings, RotErrorKind.Crossing, "{0} cruces en líneas de rotura");
            Message(res, o.Segments && mesh != null, RotErrorKind.Segment, "{0} segmentos sin incluir en superficie");
            if (res.Messages.Count == 0) res.Messages.Add("No se han encontrado errores");
            return res;
        }

        static int Segments(RotLine l) { return l.Closed ? l.Pts.Count : l.Pts.Count - 1; }

        static void Message(RotVerifyResult res, bool asked, RotErrorKind kind, string format)
        {
            int n = res.Count(kind);
            if (asked && n > 0) res.Messages.Add(string.Format(format, n));
        }

        sealed class Seen
        {
            readonly HashSet<string> _set = new HashSet<string>();
            readonly double _scale;
            public Seen(double step) { _scale = 1.0 / Math.Max(step, 1e-9); }
            string Key(double x, double y) { return Math.Round(x * _scale).ToString("R") + "|" + Math.Round(y * _scale).ToString("R"); }
            public bool Add(double x, double y) { return _set.Add(Key(x, y)); }
            public bool Add(double x1, double y1, double x2, double y2)
            {
                string a = Key(x1, y1), b = Key(x2, y2);
                return _set.Add(string.CompareOrdinal(a, b) <= 0 ? a + "#" + b : b + "#" + a);
            }
        }

        // ------------------------------------------------------------------ vértices sueltos y cotas

        static void VerticesAgainstPoints(List<RotLine> lines, IList<PointRecord> points, RotVerifyOptions o, RotVerifyResult res)
        {
            var match = new RotPointMatch(points, o.VertexTolerance);
            var loose = new Seen(1e-3);
            var elev = new Seen(1e-3);
            foreach (var line in lines)
                foreach (var v in line.Pts)
                {
                    var p = match.Find(v.X, v.Y);
                    if (p == null)
                    {
                        if (o.LooseVertices && loose.Add(v.X, v.Y)) res.Marks.Add(new RotMark { Kind = RotErrorKind.LooseVertex, X = v.X, Y = v.Y, Z = v.Z });
                    }
                    else if (o.Elevations && line.Is3D && p.HasZ && Math.Abs(v.Z - p.Z) > o.ElevationTolerance && elev.Add(v.X, v.Y))
                        res.Marks.Add(new RotMark { Kind = RotErrorKind.Elevation, X = v.X, Y = v.Y, Z = v.Z });
                }
        }

        // ------------------------------------------------------------------ puntos en línea

        static void PointsOnLines(List<RotLine> lines, IList<PointRecord> points, RotVerifyOptions o, RotVerifyResult res)
        {
            var match = new RotPointMatch(points, o.LineTolerance);
            var done = new HashSet<PointRecord>();
            foreach (var line in lines)
            {
                int n = line.Pts.Count;
                for (int i = 0; i < Segments(line); i++)
                {
                    var a = line.Pts[i];
                    var b = line.Pts[(i + 1) % n];
                    foreach (var p in match.OnSegment(a, b))
                    {
                        if (NearAnyVertex(line, p, o.LineTolerance) || !done.Add(p)) continue;
                        res.Marks.Add(new RotMark { Kind = RotErrorKind.PointOnLine, X = p.X, Y = p.Y, Z = p.HasZ ? p.Z : 0 });
                    }
                }
            }
        }

        static bool NearAnyVertex(RotLine line, PointRecord p, double tol)
        {
            double t2 = tol * tol;
            foreach (var v in line.Pts)
            {
                double dx = v.X - p.X, dy = v.Y - p.Y;
                if (dx * dx + dy * dy <= t2) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ cruces

        sealed class Seg
        {
            public double Ax, Ay, Bx, By;
        }

        /// <summary>Cruces propios de los tramos, en planta y a cota 0 como el programa de referencia. Los extremos que se tocan no cuentan; los tramos paralelos tampoco.</summary>
        static void Crossings(List<RotLine> lines, RotVerifyOptions o, RotVerifyResult res)
        {
            var segs = new List<Seg>();
            foreach (var line in lines)
            {
                int n = line.Pts.Count;
                for (int i = 0; i < Segments(line); i++)
                {
                    var a = line.Pts[i];
                    var b = line.Pts[(i + 1) % n];
                    if (Math.Abs(a.X - b.X) < 1e-12 && Math.Abs(a.Y - b.Y) < 1e-12) continue;
                    segs.Add(new Seg { Ax = a.X, Ay = a.Y, Bx = b.X, By = b.Y });
                }
            }
            if (segs.Count < 2) return;

            double total = 0, max = 0;
            foreach (var s in segs) { double l = Math.Sqrt((s.Bx - s.Ax) * (s.Bx - s.Ax) + (s.By - s.Ay) * (s.By - s.Ay)); total += l; if (l > max) max = l; }
            double cell = Math.Max(1.0, Math.Max(2 * total / segs.Count, max / 64));
            var grid = new Dictionary<long, List<int>>();
            for (int k = 0; k < segs.Count; k++)
            {
                var s = segs[k];
                long i0 = (long)Math.Floor(Math.Min(s.Ax, s.Bx) / cell), i1 = (long)Math.Floor(Math.Max(s.Ax, s.Bx) / cell);
                long j0 = (long)Math.Floor(Math.Min(s.Ay, s.By) / cell), j1 = (long)Math.Floor(Math.Max(s.Ay, s.By) / cell);
                for (long i = i0; i <= i1; i++)
                    for (long j = j0; j <= j1; j++)
                    {
                        long key = (i << 32) ^ (j & 0xFFFFFFFFL);
                        List<int> list;
                        if (!grid.TryGetValue(key, out list)) grid[key] = list = new List<int>();
                        list.Add(k);
                    }
            }

            var tested = new HashSet<long>();
            var seen = new Seen(1e-3);
            foreach (var list in grid.Values)
                for (int x = 0; x < list.Count; x++)
                    for (int y = x + 1; y < list.Count; y++)
                    {
                        int p = list[x], q = list[y];
                        long pair = (long)Math.Min(p, q) * segs.Count + Math.Max(p, q);
                        if (!tested.Add(pair)) continue;
                        double cx, cy;
                        if (Cross(segs[p], segs[q], o.VertexTolerance, out cx, out cy) && seen.Add(cx, cy))
                            res.Marks.Add(new RotMark { Kind = RotErrorKind.Crossing, X = cx, Y = cy, Z = 0 });
                    }
        }

        static bool Cross(Seg s, Seg t, double tol, out double x, out double y)
        {
            x = y = 0;
            double rx = s.Bx - s.Ax, ry = s.By - s.Ay, sx = t.Bx - t.Ax, sy = t.By - t.Ay;
            double denom = rx * sy - ry * sx;
            double lr = Math.Sqrt(rx * rx + ry * ry), ls = Math.Sqrt(sx * sx + sy * sy);
            if (Math.Abs(denom) < 1e-12 * lr * ls) return false;
            double qx = t.Ax - s.Ax, qy = t.Ay - s.Ay;
            double u = (qx * sy - qy * sx) / denom, v = (qx * ry - qy * rx) / denom;
            double eu = tol / lr, ev = tol / ls;
            if (u <= eu || u >= 1 - eu || v <= ev || v >= 1 - ev) return false;
            x = s.Ax + u * rx;
            y = s.Ay + u * ry;
            return true;
        }

        // ------------------------------------------------------------------ segmentos sin incluir en la superficie

        /// <summary>
        /// Los tramos entre dos vértices consecutivos que no son una arista de la malla (o cuyos extremos no son vértices de la malla). Una marca por tramo
        /// distinto: centro en su punto medio, con la cota media, y radio la mitad de su longitud en planta.
        /// </summary>
        static void MissingSegments(List<RotLine> lines, TriMesh mesh, RotVerifyOptions o, RotVerifyResult res)
        {
            double tol = Math.Max(o.VertexTolerance, 1e-6);
            double cell = Math.Max(1.0, 4 * tol);
            var grid = new Dictionary<long, List<int>>();
            for (int v = 0; v < mesh.VertexCount; v++)
            {
                long key = (((long)Math.Floor(mesh.X[v] / cell)) << 32) ^ (((long)Math.Floor(mesh.Y[v] / cell)) & 0xFFFFFFFFL);
                List<int> list;
                if (!grid.TryGetValue(key, out list)) grid[key] = list = new List<int>();
                list.Add(v);
            }
            Func<double, double, int> lookup = (x, y) =>
            {
                long ci = (long)Math.Floor(x / cell), cj = (long)Math.Floor(y / cell);
                int best = -1;
                double bd = tol * tol;
                for (long i = ci - 1; i <= ci + 1; i++)
                    for (long j = cj - 1; j <= cj + 1; j++)
                    {
                        List<int> list;
                        if (!grid.TryGetValue((i << 32) ^ (j & 0xFFFFFFFFL), out list)) continue;
                        foreach (int v in list)
                        {
                            double dx = mesh.X[v] - x, dy = mesh.Y[v] - y, d = dx * dx + dy * dy;
                            if (d <= bd) { bd = d; best = v; }
                        }
                    }
                return best;
            };

            var seen = new Seen(1e-3);
            foreach (var line in lines)
            {
                int n = line.Pts.Count;
                for (int i = 0; i < Segments(line); i++)
                {
                    var a = line.Pts[i];
                    var b = line.Pts[(i + 1) % n];
                    double len = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                    if (len <= tol) continue;
                    int va = lookup(a.X, a.Y), vb = lookup(b.X, b.Y);
                    int tri, idx;
                    bool included = va >= 0 && vb >= 0 && va != vb && (mesh.FindEdge(va, vb, out tri, out idx) || mesh.FindEdge(vb, va, out tri, out idx));
                    if (included || !seen.Add(a.X, a.Y, b.X, b.Y)) continue;
                    res.Marks.Add(new RotMark { Kind = RotErrorKind.Segment, X = (a.X + b.X) / 2, Y = (a.Y + b.Y) / 2, Z = (a.Z + b.Z) / 2, Radius = len / 2 });
                }
            }
        }
    }
}
