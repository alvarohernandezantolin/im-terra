using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de la unión de curvas (spec 022b, RF-4) [REF «Unión de Curvas»].</summary>
    public sealed class CurveJoinOptions
    {
        public double Tolerance = 0.01;
        /// <summary>Inserta un vértice intermedio en el punto de unión (el punto medio de los dos extremos).</summary>
        public bool InsertMidVertex;
        /// <summary>Elimina los vértices extremos que se unen (el segmento nuevo va entre los vecinos).</summary>
        public bool RemoveEndVertices;
        public bool ConsiderLayer, ConsiderZ;
        public double ZTolerance;
    }

    /// <summary>
    /// Unir curvas (spec 022b, RF-4; D-D): une por el par de extremos más cercano dentro de la tolerancia (sin unir una polilínea consigo misma, para no formar lazos),
    /// con las condiciones de capa y de cota; repite hasta que no quede ningún par. La cota de cada vértice se conserva.
    /// </summary>
    public static class CurveJoin
    {
        public static List<CurveLine> Apply(IList<CurveLine> lines, CurveJoinOptions o, out CurveReport report)
        {
            if (o.Tolerance < 0) throw new ArgumentOutOfRangeException(nameof(o), "La tolerancia de unión no puede ser negativa.");
            var rep = new CurveReport();
            report = rep;
            var all = lines.Select(l => l.Copy()).ToList();
            var alive = new List<bool>(all.Select(l => true));
            double cs = Math.Max(o.Tolerance, 1e-6);
            var index = new Dictionary<long, List<int>>();
            Func<double, long> cell = v => (long)Math.Floor(v / cs);
            Func<XYZ, long> key = p => cell(p.X) * 1000003L + cell(p.Y);
            Func<int, int, XYZ> endPt = (id, end) => end == 0 ? all[id].Pts[0] : all[id].Pts[all[id].Count - 1];
            Action<int> addLine = id =>
            {
                if (all[id].Closed || all[id].Count < 2) return;
                for (int e = 0; e < 2; e++)
                {
                    long k = key(endPt(id, e));
                    if (!index.TryGetValue(k, out var l)) index[k] = l = new List<int>();
                    l.Add(id * 2 + e);
                }
            };
            for (int i = 0; i < all.Count; i++) addLine(i);
            var zPairs = new HashSet<long>();
            for (int start = 0; start < all.Count; start++)
            {
                int id = start;
                while (alive[id] && !all[id].Closed && all[id].Count >= 2)
                {
                    double best = double.MaxValue; int bo = -1, be = 0, bm = 0;
                    for (int e = 0; e < 2; e++)
                    {
                        XYZ p = endPt(id, e);
                        long cx = cell(p.X), cy = cell(p.Y);
                        for (long dx = -1; dx <= 1; dx++)
                            for (long dy = -1; dy <= 1; dy++)
                            {
                                if (!index.TryGetValue((cx + dx) * 1000003L + (cy + dy), out var list)) continue;
                                foreach (int code in list)
                                {
                                    int other = code / 2, oe = code % 2;
                                    if (other == id || !alive[other]) continue;
                                    if (o.ConsiderLayer && !string.Equals(all[id].Layer, all[other].Layer, StringComparison.OrdinalIgnoreCase)) continue;
                                    XYZ q = endPt(other, oe);
                                    double d = CurveGeom.Dist(p, q);
                                    if (d > o.Tolerance + 1e-12 || d >= best) continue;
                                    if (o.ConsiderZ && Math.Abs(p.Z - q.Z) > o.ZTolerance + 1e-12)
                                    {
                                        long pk = Math.Min(id, other) * 4000003L + Math.Max(id, other);
                                        if (zPairs.Add(pk)) { rep.Unjoined++; rep.Marks.Add(new XYZ((p.X + q.X) / 2, (p.Y + q.Y) / 2, p.Z)); }
                                        continue;
                                    }
                                    best = d; bo = other; be = e; bm = oe;
                                }
                            }
                    }
                    if (bo < 0) break;
                    // se amplía A en su sitio (copias propias): evita el coste cuadrático al encadenar muchos tramos
                    var A = all[id]; var B = all[bo];
                    if (be == 0) A.Pts.Reverse();      // el final de A se junta con B
                    if (bm == 1) B.Pts.Reverse();      // el inicio de B es el extremo que se une
                    XYZ ea = A.Pts[A.Count - 1], sb = B.Pts[0];
                    var pts = A.Pts;
                    if (o.RemoveEndVertices && A.Count > 2 && B.Count > 2) { pts.RemoveAt(pts.Count - 1); pts.AddRange(B.Pts.Skip(1)); }
                    else if (o.InsertMidVertex) { pts.RemoveAt(pts.Count - 1); pts.Add(CurveGeom.Lerp(ea, sb, 0.5)); pts.AddRange(B.Pts.Skip(1)); }
                    else if (CurveGeom.Dist(ea, sb) < 1e-9) pts.AddRange(B.Pts.Skip(1));
                    else pts.AddRange(B.Pts);
                    alive[bo] = false; all[bo] = null;
                    addLine(id);                       // las entradas antiguas del índice quedan obsoletas y se ignoran por la distancia real
                    rep.Joined++;
                }
            }
            return all.Where((l, i) => alive[i]).ToList();
        }
    }

    /// <summary>Partir curvas (spec 022b, RF-5): cada cruce con la polilínea de referencia parte la polilínea en dos; el vértice de cruce queda en las dos.</summary>
    public static class CurveSplit
    {
        internal static List<double[]> Crossings(CurveLine line, CurveLine reference)
        {
            // lista de (índice de segmento, t, índice de referencia) ordenada a lo largo de la línea
            var res = new List<double[]>();
            var p = CurveGeom.Cycle(line); var r = CurveGeom.Cycle(reference);
            for (int i = 0; i + 1 < p.Count; i++)
                for (int j = 0; j + 1 < r.Count; j++)
                    if (CurveGeom.Cross(p[i], p[i + 1], r[j], r[j + 1], out double t, out double u)) res.Add(new[] { i, t, j });
            res.Sort((x, y) => x[0] != y[0] ? x[0].CompareTo(y[0]) : x[1].CompareTo(y[1]));
            // quitar cruces repetidos en el mismo punto (vértice de la referencia o de la línea)
            var uniq = new List<double[]>();
            foreach (var c in res)
            {
                if (uniq.Count > 0)
                {
                    var l = uniq[uniq.Count - 1];
                    if (Math.Abs((l[0] + l[1]) - (c[0] + c[1])) < 1e-9) continue;
                    if (l[0] + 1 == c[0] && Math.Abs(l[1] - 1) < 1e-9 && Math.Abs(c[1]) < 1e-9) continue;
                }
                uniq.Add(c);
            }
            return uniq;
        }

        public static List<CurveLine> Apply(IList<CurveLine> lines, CurveLine reference, out int cut)
        {
            cut = 0;
            var res = new List<CurveLine>();
            foreach (var line in lines)
            {
                var cr = Crossings(line, reference);
                if (cr.Count == 0) { res.Add(line.Copy()); continue; }
                cut++;
                var p = CurveGeom.Cycle(line);
                var cur = new List<XYZ> { p[0] };
                int ci = 0;
                for (int i = 0; i + 1 < p.Count; i++)
                {
                    while (ci < cr.Count && (int)cr[ci][0] == i)
                    {
                        var pt = CurveGeom.Lerp(p[i], p[i + 1], cr[ci][1]);
                        if (CurveGeom.Dist(cur[cur.Count - 1], pt) > 1e-9) cur.Add(pt);
                        if (cur.Count >= 2) res.Add(new CurveLine(cur, false, line.Layer));
                        cur = new List<XYZ> { pt };
                        ci++;
                    }
                    if (CurveGeom.Dist(cur[cur.Count - 1], p[i + 1]) > 1e-9) cur.Add(p[i + 1]);
                }
                if (cur.Count >= 2) res.Add(new CurveLine(cur, false, line.Layer));
            }
            return res;
        }
    }

    /// <summary>Recortar (spec 022b, RF-6): corta las polilíneas por el borde en cada cruce y borra el interior o el exterior (regla par-impar con varios anillos).</summary>
    public static class CurveClip
    {
        public static List<CurveLine> Apply(IList<CurveLine> lines, IList<IList<XYZ>> border, bool deleteInside)
        {
            if (border == null || border.Count == 0) throw new ArgumentException("Falta el borde de recorte.");
            var res = new List<CurveLine>();
            var edge = new CurveLine();
            foreach (var ring in border)
            {
                edge.Pts.Clear(); edge.Pts.AddRange(ring); edge.Closed = true;
                // cada anillo parte las polilíneas; se acumula la partición con todos
            }
            var pieces = new List<CurveLine>(lines.Select(l => l.Copy()));
            foreach (var ring in border)
            {
                var r = new CurveLine(ring, true);
                pieces = CurveSplit.Apply(pieces, r, out _);
            }
            foreach (var piece in pieces)
            {
                if (piece.Count < 2) continue;
                // un tramo entero cae a un lado: se decide por su punto medio de longitud
                double half = piece.Length2D() / 2, acc = 0; XYZ mid = piece.Pts[0];
                for (int i = 1; i < piece.Count; i++)
                {
                    double l = CurveGeom.Dist(piece.Pts[i - 1], piece.Pts[i]);
                    if (acc + l >= half) { mid = CurveGeom.Lerp(piece.Pts[i - 1], piece.Pts[i], l < 1e-12 ? 0 : (half - acc) / l); break; }
                    acc += l;
                }
                bool inside = GridGeom.InsideEvenOdd(border, mid.X, mid.Y);
                if (inside != deleteInside) res.Add(piece);
            }
            return res;
        }
    }

    /// <summary>Herramientas sobre la cota de las curvas (spec 022b, RF-7 y RF-8).</summary>
    public static class CurveContourTools
    {
        /// <summary>Verdadero si la cota es múltiplo de <paramref name="multiple"/> (o está a menos de <paramref name="tolerance"/> de uno): curva directora.</summary>
        public static bool IsMajor(double z, double multiple, double tolerance)
        {
            if (!(multiple > 0)) throw new ArgumentOutOfRangeException(nameof(multiple), "El múltiplo debe ser positivo.");
            double k = Math.Round(z / multiple);
            return Math.Abs(z - k * multiple) <= tolerance + 1e-9;
        }

        public static CurveLine SetAllZ(CurveLine l, double z)
        {
            return new CurveLine(l.Pts.Select(p => new XYZ(p.X, p.Y, z)), l.Closed, l.Layer);
        }

        public static CurveLine SetVertexZ(CurveLine l, int index, double z)
        {
            if (index < 0 || index >= l.Count) throw new ArgumentException("Vértice no encontrado");
            var c = l.Copy(); c.Pts[index] = new XYZ(c.Pts[index].X, c.Pts[index].Y, z); return c;
        }

        /// <summary>Cota del vértice interpolada entre el anterior y el siguiente por la distancia; solo un vértice intermedio.</summary>
        public static CurveLine InterpolateVertexZ(CurveLine l, int index)
        {
            if (index <= 0 || index >= l.Count - 1) throw new ArgumentException("Debe ser un vértice intermedio");
            return InterpolateBetween(l, index - 1, index + 1);
        }

        /// <summary>Interpola la cota de los vértices intermedios entre dos vértices (por la distancia a lo largo de la línea).</summary>
        public static CurveLine InterpolateBetween(CurveLine l, int a, int b)
        {
            if (a > b) { int t = a; a = b; b = t; }
            if (a < 0 || b >= l.Count || b - a < 2) throw new ArgumentException("Debe haber al menos un vértice intermedio");
            var c = l.Copy();
            double total = 0; for (int i = a + 1; i <= b; i++) total += CurveGeom.Dist(l.Pts[i - 1], l.Pts[i]);
            double acc = 0;
            for (int i = a + 1; i < b; i++)
            {
                acc += CurveGeom.Dist(l.Pts[i - 1], l.Pts[i]);
                double z = total < 1e-12 ? l.Pts[a].Z : l.Pts[a].Z + (l.Pts[b].Z - l.Pts[a].Z) * acc / total;
                c.Pts[i] = new XYZ(l.Pts[i].X, l.Pts[i].Y, z);
            }
            return c;
        }

        /// <summary>
        /// Elevar a las curvas (D-E): añade a la polilínea un vértice en cada cruce con las curvas de nivel (cota constante de cada curva = la de su primer vértice) y
        /// da cota a los vértices intermedios sin ella (NaN o 0) interpolando por la distancia entre cruces vecinos.
        /// </summary>
        public static CurveLine ElevateToContours(CurveLine line, IList<CurveLine> contours, out int crossings)
        {
            var src = CurveGeom.Cycle(line);
            var items = new List<double[]>();      // (segmento, t, cota)
            foreach (var c in contours)
            {
                if (c.Count == 0) continue;
                double z = c.Pts[0].Z;
                var cp = CurveGeom.Cycle(c);
                for (int i = 0; i + 1 < src.Count; i++)
                    for (int j = 0; j + 1 < cp.Count; j++)
                        if (CurveGeom.Cross(src[i], src[i + 1], cp[j], cp[j + 1], out double t, out _)) items.Add(new[] { i, t, z });
            }
            items.Sort((x, y) => x[0] != y[0] ? x[0].CompareTo(y[0]) : x[1].CompareTo(y[1]));
            crossings = items.Count;
            var pts = new List<XYZ>(); var fixedZ = new List<bool>();
            int k = 0;
            for (int i = 0; i < src.Count - 1; i++)
            {
                bool hasZ = !double.IsNaN(src[i].Z) && src[i].Z != 0;
                pts.Add(src[i]); fixedZ.Add(hasZ);
                while (k < items.Count && (int)items[k][0] == i)
                {
                    var a = src[i]; var b = src[i + 1];
                    pts.Add(new XYZ(a.X + (b.X - a.X) * items[k][1], a.Y + (b.Y - a.Y) * items[k][1], items[k][2])); fixedZ.Add(true);
                    k++;
                }
            }
            if (!line.Closed) { pts.Add(src[src.Count - 1]); fixedZ.Add(!double.IsNaN(src[src.Count - 1].Z) && src[src.Count - 1].Z != 0); }
            // cota de los vértices sin ella: interpolar entre vértices con cota
            for (int i = 0; i < pts.Count; i++)
            {
                if (fixedZ[i]) continue;
                int lo = i - 1; while (lo >= 0 && !fixedZ[lo]) lo--;
                int hi = i + 1; while (hi < pts.Count && !fixedZ[hi]) hi++;
                double z;
                if (lo < 0 && hi >= pts.Count) z = 0;
                else if (lo < 0) z = pts[hi].Z;
                else if (hi >= pts.Count) z = pts[lo].Z;
                else
                {
                    double d1 = 0, d2 = 0;
                    for (int q = lo + 1; q <= i; q++) d1 += CurveGeom.Dist(pts[q - 1], pts[q]);
                    for (int q = i + 1; q <= hi; q++) d2 += CurveGeom.Dist(pts[q - 1], pts[q]);
                    z = pts[lo].Z + (pts[hi].Z - pts[lo].Z) * (d1 + d2 < 1e-12 ? 0 : d1 / (d1 + d2));
                }
                pts[i] = new XYZ(pts[i].X, pts[i].Y, z);
            }
            return new CurveLine(pts, line.Closed, line.Layer);
        }
    }

    /// <summary>
    /// Interpolar curvas (spec 022b, RF-9): <paramref name="n"/> curvas entre dos polilíneas por <b>casado de vértices</b> [REF Curvado]: desde los primeros vértices se avanza
    /// eligiendo la menor de tres distancias (siguiente de A con el actual de B, siguiente de B con el actual de A, siguientes de ambas); cada curva intermedia interpola
    /// la posición y la cota linealmente.
    /// </summary>
    public static class CurveInterpolate
    {
        public static List<CurveLine> Apply(CurveLine a, CurveLine b, int n)
        {
            if (n < 1) throw new ArgumentOutOfRangeException(nameof(n), "Polilíneas a interpolar: al menos 1.");
            if (a.Closed != b.Closed) throw new ArgumentException("Ambas polilíneas deben ser cerradas o abiertas");
            if (a.Count < 2 || b.Count < 2) throw new ArgumentException("Cada polilínea necesita al menos dos vértices.");
            if (Math.Abs(a.Pts[0].Z - b.Pts[0].Z) < 1e-9) throw new ArgumentException("Las polilíneas tienen la misma cota");
            var pairs = new List<XYZ[]>();
            int i = 0, j = 0;
            pairs.Add(new[] { a.Pts[0], b.Pts[0] });
            while (i < a.Count - 1 || j < b.Count - 1)
            {
                double d1 = i < a.Count - 1 ? CurveGeom.Dist(a.Pts[i + 1], b.Pts[j]) : double.MaxValue;
                double d2 = j < b.Count - 1 ? CurveGeom.Dist(a.Pts[i], b.Pts[j + 1]) : double.MaxValue;
                double d3 = i < a.Count - 1 && j < b.Count - 1 ? CurveGeom.Dist(a.Pts[i + 1], b.Pts[j + 1]) : double.MaxValue;
                if (d3 <= d1 && d3 <= d2) { i++; j++; }
                else if (d1 <= d2) i++;
                else j++;
                pairs.Add(new[] { a.Pts[i], b.Pts[j] });
            }
            var res = new List<CurveLine>();
            for (int k = 1; k <= n; k++)
            {
                double t = (double)k / (n + 1);
                res.Add(new CurveLine(pairs.Select(p => CurveGeom.Lerp(p[0], p[1], t)), a.Closed, a.Layer));
            }
            return res;
        }
    }
}
