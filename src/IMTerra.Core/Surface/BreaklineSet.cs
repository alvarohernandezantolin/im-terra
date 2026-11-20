using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Una línea de rotura de entrada: polilínea con sus vértices (cota NaN = sin cota) y la capa de la que procede.</summary>
    public class SurfaceBreakline
    {
        public List<XYZ> Points = new List<XYZ>();
        /// <summary>Polilínea cerrada: se añade el segmento del último vértice al primero.</summary>
        public bool Closed;
        /// <summary>Capa de rotura (se guarda en la tabla de capas del .SUP).</summary>
        public string Layer = "ROT-LINEAS";
        /// <summary>Color AutoCAD (índice) de la capa de rotura en la tabla del .SUP.</summary>
        public int Color = 7;
        /// <summary>Tipo de línea: <see cref="TriMesh.EdgeBreak"/> (rotura), <see cref="TriMesh.EdgeContour"/> o <see cref="TriMesh.EdgeIsland"/>.</summary>
        public int Kind = TriMesh.EdgeBreak;
    }

    /// <summary>Vértice de rotura ya resuelto: coordenadas, cota (NaN si no tiene) y el punto topográfico con el que coincide (−1 si ninguno).</summary>
    public class BreakVertex
    {
        public double X, Y, Z;
        public int PointIndex = -1;
        public bool HasZ { get { return !double.IsNaN(Z); } }
    }

    /// <summary>Segmento de rotura entre dos vértices de <see cref="BreaklineData.Vertices"/>.</summary>
    public class BreakSegment
    {
        public int A, B;
        public string Layer;
        public int Color;
        /// <summary>Indicadores de la arista (rotura, contorno, isla); un tramo repetido acumula los de todas sus apariciones.</summary>
        public int Flags = TriMesh.EdgeBreak;
    }

    /// <summary>Roturas normalizadas: vértices únicos con cota y segmentos, más los contadores y avisos de la normalización.</summary>
    public class BreaklineData
    {
        public List<BreakVertex> Vertices = new List<BreakVertex>();
        public List<BreakSegment> Segments = new List<BreakSegment>();
        /// <summary>Vértices de rotura que tomaron la cota de un punto topográfico coincidente.</summary>
        public int SnappedToPoints;
        /// <summary>Vértices de rotura sin cota (ni de punto ni de la polilínea).</summary>
        public int NullZ;
        /// <summary>Segmentos de longitud cero descartados.</summary>
        public int SkippedDegenerate;
        /// <summary>Vértices compartidos por varias roturas con cotas distintas (se toma la media).</summary>
        public int ConflictingZ;
        /// <summary>Números (desde 1, en el orden de entrada) de las líneas de rotura que no tienen ningún vértice sobre un punto topográfico.</summary>
        public List<int> LinesWithoutPoints = new List<int>();
        /// <summary>Posiciones de los cruces entre roturas en los que se insertó un vértice (con su cota).</summary>
        public List<XYZ> Crossings = new List<XYZ>();
        public List<string> Warnings = new List<string>();
    }

    /// <summary>Normalización de las líneas de rotura antes de triangular (spec 005, RF-5, RF-6).</summary>
    public static class BreaklineSet
    {
        /// <summary>
        /// Convierte las polilíneas en vértices únicos y segmentos. La cota de cada vértice es la del punto topográfico situado a
        /// <paramref name="snapDistance"/> o menos; si no hay punto, la de la propia polilínea; si tampoco, queda sin cota.
        /// Los vértices coincidentes (a menos de <paramref name="tolerance"/>) de distintas roturas se unen.
        /// </summary>
        public static BreaklineData Normalize(IList<XYZ> points, IList<SurfaceBreakline> lines, double tolerance, double snapDistance)
        {
            var res = new BreaklineData();
            if (lines == null || lines.Count == 0) return res;
            double tol = Math.Max(tolerance, 1e-6);
            snapDistance = Math.Max(snapDistance, 0);

            // Índice de puntos topográficos para la búsqueda a ≤ snapDistance
            double cs = Math.Max(snapDistance * 4, 1e-3);
            var grid = new Dictionary<CellKey, List<int>>();
            if (points != null && snapDistance > 0)
                for (int i = 0; i < points.Count; i++)
                {
                    var k = new CellKey((long)Math.Floor(points[i].X / cs), (long)Math.Floor(points[i].Y / cs));
                    List<int> l;
                    if (!grid.TryGetValue(k, out l)) grid[k] = l = new List<int>();
                    l.Add(i);
                }

            var vertexOf = new Dictionary<CellKey, int>();
            int lineNo = 0;
            foreach (var line in lines)
            {
                lineNo++;
                if (line == null || line.Points == null) continue;
                var ids = new List<int>();
                foreach (var p in line.Points)
                {
                    if (double.IsNaN(p.X) || double.IsNaN(p.Y) || double.IsInfinity(p.X) || double.IsInfinity(p.Y)) continue;
                    int id = VertexFor(p, points, grid, cs, snapDistance, tol, vertexOf, res);
                    if (ids.Count == 0 || ids[ids.Count - 1] != id) ids.Add(id);
                }
                if (line.Closed && ids.Count > 2 && ids[0] == ids[ids.Count - 1]) ids.RemoveAt(ids.Count - 1);
                if (line.Kind == TriMesh.EdgeBreak && ids.Count >= 2)
                {
                    bool supported = false;
                    foreach (int id in ids) if (res.Vertices[id].PointIndex >= 0) { supported = true; break; }
                    if (!supported) res.LinesWithoutPoints.Add(lineNo);
                }
                if (ids.Count < 2) { res.SkippedDegenerate++; continue; }
                int n = ids.Count;
                int segs = line.Closed && n > 2 ? n : n - 1;
                for (int s = 0; s < segs; s++)
                {
                    int a = ids[s], b = ids[(s + 1) % n];
                    if (a == b) { res.SkippedDegenerate++; continue; }
                    res.Segments.Add(new BreakSegment { A = a, B = b, Layer = line.Kind == TriMesh.EdgeBreak ? (string.IsNullOrEmpty(line.Layer) ? "ROT-LINEAS" : line.Layer) : null, Color = line.Color, Flags = line.Kind });
                }
            }

            // Solo cuentan los vértices de líneas de rotura: los de contorno e islas toman la cota de la superficie
            var inBreak = new bool[res.Vertices.Count];
            foreach (var sg in res.Segments) if ((sg.Flags & TriMesh.EdgeBreak) != 0) { inBreak[sg.A] = true; inBreak[sg.B] = true; }
            for (int i = 0; i < inBreak.Length; i++) if (inBreak[i] && !res.Vertices[i].HasZ) res.NullZ++;
            if (res.NullZ > 0)
                res.Warnings.Add(res.NullZ.ToString(CultureInfo.InvariantCulture) + " vértice(s) de rotura sin cota (ni punto coincidente ni cota de la polilínea).");
            if (res.ConflictingZ > 0)
                res.Warnings.Add(res.ConflictingZ.ToString(CultureInfo.InvariantCulture) + " vértice(s) compartido(s) por varias roturas con cotas distintas: se ha tomado la media.");
            return res;
        }

        static int VertexFor(XYZ p, IList<XYZ> points, Dictionary<CellKey, List<int>> grid, double cs, double snap, double tol,
            Dictionary<CellKey, int> vertexOf, BreaklineData res)
        {
            // ¿Coincide con un punto topográfico?
            int pi = -1;
            double bestD2 = snap * snap;
            if (points != null && snap > 0)
            {
                long cx = (long)Math.Floor(p.X / cs), cy = (long)Math.Floor(p.Y / cs);
                for (long dx = -1; dx <= 1; dx++)
                    for (long dy = -1; dy <= 1; dy++)
                    {
                        List<int> l;
                        if (!grid.TryGetValue(new CellKey(cx + dx, cy + dy), out l)) continue;
                        foreach (int i in l)
                        {
                            double ddx = points[i].X - p.X, ddy = points[i].Y - p.Y;
                            double d2 = ddx * ddx + ddy * ddy;
                            if (d2 <= bestD2) { bestD2 = d2; pi = i; }
                        }
                    }
            }
            double x = p.X, y = p.Y, z = p.Z;
            if (pi >= 0) { x = points[pi].X; y = points[pi].Y; z = points[pi].Z; }

            // ¿Ya existe un vértice de rotura en el mismo sitio?
            var key = new CellKey((long)Math.Round(x / tol), (long)Math.Round(y / tol));
            int existing;
            if (vertexOf.TryGetValue(key, out existing))
            {
                var v = res.Vertices[existing];
                if (pi >= 0 && v.PointIndex < 0) { v.PointIndex = pi; v.X = x; v.Y = y; v.Z = z; res.SnappedToPoints++; }
                else if (pi < 0 && v.PointIndex < 0 && !double.IsNaN(z))
                {
                    if (!v.HasZ) v.Z = z;
                    else if (Math.Abs(v.Z - z) > 1e-6) { v.Z = (v.Z + z) / 2; res.ConflictingZ++; }
                }
                return existing;
            }
            var nv = new BreakVertex { X = x, Y = y, Z = z, PointIndex = pi };
            if (pi >= 0) res.SnappedToPoints++;
            res.Vertices.Add(nv);
            vertexOf[key] = res.Vertices.Count - 1;
            return res.Vertices.Count - 1;
        }

        struct CellKey : IEquatable<CellKey>
        {
            readonly long _x, _y;
            public CellKey(long x, long y) { _x = x; _y = y; }
            public bool Equals(CellKey o) { return _x == o._x && _y == o._y; }
            public override bool Equals(object o) { return o is CellKey && Equals((CellKey)o); }
            public override int GetHashCode() { return unchecked((int)(_x * 73856093L ^ _y * 19349663L)); }
        }
    }
}
