using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Un vértice del resultado de una edición.</summary>
    public sealed class VertexItem
    {
        /// <summary>Índice del vértice original, o -1 si es nuevo.</summary>
        public int Source = -1;
        public XYZ Point;
        /// <summary>El tramo que empieza en este vértice no es ninguno de los originales: queda recto (sin arco).</summary>
        public bool Straight;
        /// <summary>Si tiene valor, el «bulge» del tramo que empieza aquí, en lugar del original o del recto (al unir otra polilínea con arcos).</summary>
        public double? Bulge;
    }

    /// <summary>
    /// Cómo queda una polilínea tras editarla: qué vértices se conservan, cuáles entran y qué tramos pasan a rectos, para que el CAD pueda cambiarla en su
    /// sitio sin perder los arcos ni los anchos de lo que no se toca.
    /// </summary>
    public sealed class VertexEdit
    {
        public List<VertexItem> Items = new List<VertexItem>();
        public bool Closed;
        public int Removed, Added;

        public CurveLine ToLine(string layer = "") { return new CurveLine(Items.Select(i => i.Point), Closed, layer); }
    }

    /// <summary>
    /// «Modificar curvas» y «Añadir vértices» (spec 049, RF-7 a RF-9). Las longitudes de los lados se miden en planta; si la polilínea tiene arcos, el CAD
    /// da la longitud real de cada tramo en <c>lengths</c> (una por tramo).
    /// </summary>
    public static class CurveVertexEdit
    {
        const string NothingBetween = "Los dos puntos caen en el mismo vértice o en vértices contiguos: no hay nada que quitar.";
        const string TooFew = "La curva cerrada se quedaría con menos de tres vértices.";

        // ------------------------------------------------------------------ medidas

        public static int SegmentCount(CurveLine line) { return line.Count < 2 ? 0 : line.Closed ? line.Count : line.Count - 1; }

        /// <summary>Tramo siguiente (o anterior, con -1), dando la vuelta.</summary>
        public static int Step(CurveLine line, int segment, int delta)
        {
            int n = SegmentCount(line);
            return ((segment + delta) % n + n) % n;
        }

        public static int NearestVertex(CurveLine line, XYZ p)
        {
            int best = 0;
            for (int i = 1; i < line.Count; i++) if (CurveGeom.Dist(line.Pts[i], p) < CurveGeom.Dist(line.Pts[best], p)) best = i;
            return best;
        }

        public static int NearestSegment(CurveLine line, XYZ p)
        {
            int best = 0; double bd = double.MaxValue;
            for (int i = 0; i < SegmentCount(line); i++)
            {
                double d = SegmentDistance(p, line.Pts[i], line.Pts[(i + 1) % line.Count]);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Distancia en planta del punto a la polilínea.</summary>
        public static double DistanceTo(CurveLine line, XYZ p)
        {
            if (line.Count == 1) return CurveGeom.Dist(line.Pts[0], p);
            int s = NearestSegment(line, p);
            return SegmentDistance(p, line.Pts[s], line.Pts[(s + 1) % line.Count]);
        }

        static double SegmentDistance(XYZ p, XYZ a, XYZ b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            double t = l2 < 1e-18 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            return CurveGeom.Dist(p, CurveGeom.Lerp(a, b, t));
        }

        // ------------------------------------------------------------------ por referencia (RF-7)

        /// <summary>
        /// Quita los vértices más cercanos a los extremos de la referencia y los de en medio y pone en su lugar todos los de la referencia, en el sentido de
        /// la curva ([APP] §65). En una cerrada se quita el lado más corto (D-4).
        /// </summary>
        public static VertexEdit ReplaceByReference(CurveLine curve, IList<XYZ> reference, IList<double> lengths = null)
        {
            if (curve == null || curve.Count < 2) throw new InvalidOperationException("La curva no tiene vértices suficientes.");
            if (reference == null || reference.Count < 2) throw new InvalidOperationException("La polilínea de referencia necesita al menos dos vértices.");
            int n = curve.Count;
            var refs = reference.ToList();
            int i0 = NearestVertex(curve, refs[0]), i1 = NearestVertex(curve, refs[refs.Count - 1]);

            // vértices conservados delante y detrás de la referencia (índices originales, en el orden del resultado)
            List<int> before, after;
            int first, last;   // vértices quitados junto al principio y al final de la referencia
            if (i0 == i1)
            {
                before = Enumerable.Range(0, i0).ToList();
                after = Enumerable.Range(i0 + 1, n - i0 - 1).ToList();
                int prev = i0 > 0 ? i0 - 1 : curve.Closed ? n - 1 : -1, next = i0 < n - 1 ? i0 + 1 : curve.Closed ? 0 : -1;
                if (Gap(curve, prev, refs[refs.Count - 1]) + Gap(curve, next, refs[0]) < Gap(curve, prev, refs[0]) + Gap(curve, next, refs[refs.Count - 1])) refs.Reverse();
                first = last = i0;
            }
            else if (!curve.Closed)
            {
                if (i0 > i1) { refs.Reverse(); int t = i0; i0 = i1; i1 = t; }
                before = Enumerable.Range(0, i0).ToList();
                after = Enumerable.Range(i1 + 1, n - i1 - 1).ToList();
                first = i0; last = i1;
            }
            else
            {
                // de i0 hacia delante hasta i1, o de i1 hacia delante hasta i0: se quita el lado más corto
                if (!ForwardIsShorter(curve, i0, i1, lengths)) { refs.Reverse(); int t = i0; i0 = i1; i1 = t; }
                before = Between(n, i1, i0);
                after = new List<int>();
                first = i0; last = i1;
            }

            var res = new VertexEdit { Closed = curve.Closed };
            foreach (int i in before) res.Items.Add(Keep(curve, i));
            int start = res.Items.Count;
            foreach (var p in refs) res.Items.Add(new VertexItem { Point = new XYZ(p.X, p.Y, 0) });
            foreach (int i in after) res.Items.Add(Keep(curve, i));
            res.Added = refs.Count;
            res.Removed = n - before.Count - after.Count;
            if (curve.Closed && res.Items.Count < 3) throw new InvalidOperationException(TooFew);

            // cotas: entre el vecino conservado de delante y el de detrás; sin él, desde la cota del extremo quitado
            XYZ? a = null, b = null;
            if (before.Count > 0) a = curve.Pts[before[before.Count - 1]];
            if (after.Count > 0) b = curve.Pts[after[0]];
            else if (curve.Closed && before.Count > 0) b = curve.Pts[before[0]];
            SetHeights(res, start, refs.Count, a, b, curve.Pts[first].Z, curve.Pts[last].Z);

            if (curve.Closed) StartAtLowest(res);
            MarkStraight(res, curve);
            return res;
        }

        static double Gap(CurveLine curve, int vertex, XYZ p) { return vertex < 0 ? 0 : CurveGeom.Dist(curve.Pts[vertex], p); }

        // ------------------------------------------------------------------ por dos puntos (RF-8)

        /// <summary>
        /// Quita los vértices que quedan entre dos: en una abierta, sin tocar los extremos (D-1); en una cerrada, los del lado más corto en metros (D-3).
        /// </summary>
        public static VertexEdit RemoveBetween(CurveLine curve, int a, int b, IList<double> lengths = null)
        {
            int n = curve.Count;
            if (a < 0 || b < 0 || a >= n || b >= n) throw new ArgumentOutOfRangeException(nameof(a));
            if (a == b) throw new InvalidOperationException(NothingBetween);
            List<int> drop;
            if (!curve.Closed) drop = Between(n, Math.Min(a, b), Math.Max(a, b));
            else drop = ForwardIsShorter(curve, a, b, lengths) ? Between(n, a, b) : Between(n, b, a);
            if (drop.Count == 0) throw new InvalidOperationException(NothingBetween);
            var gone = new HashSet<int>(drop);
            var res = new VertexEdit { Closed = curve.Closed, Removed = drop.Count };
            for (int i = 0; i < n; i++) if (!gone.Contains(i)) res.Items.Add(Keep(curve, i));
            if (curve.Closed && res.Items.Count < 3) throw new InvalidOperationException(TooFew);
            MarkStraight(res, curve);
            return res;
        }

        /// <summary>Vértices que quedan estrictamente entre <paramref name="from"/> y <paramref name="to"/> yendo hacia delante (con vuelta).</summary>
        static List<int> Between(int n, int from, int to)
        {
            var res = new List<int>();
            for (int i = (from + 1) % n; i != to; i = (i + 1) % n) res.Add(i);
            return res;
        }

        /// <summary>En una cerrada, si el lado de <paramref name="a"/> a <paramref name="b"/> hacia delante es el corto (con empate, el de menos vértices).</summary>
        static bool ForwardIsShorter(CurveLine curve, int a, int b, IList<double> lengths)
        {
            int n = curve.Count;
            if (lengths != null && lengths.Count != n) throw new ArgumentException("Debe haber una longitud por tramo.", nameof(lengths));
            Func<int, double> segment = i => lengths != null ? lengths[i] : CurveGeom.Dist(curve.Pts[i], curve.Pts[(i + 1) % n]);
            double forward = 0, total = 0;
            for (int i = 0; i < n; i++) total += segment(i);
            for (int i = a; i != b; i = (i + 1) % n) forward += segment(i);
            double rest = total - forward;
            if (Math.Abs(forward - rest) > 1e-6) return forward < rest;
            return Between(n, a, b).Count <= Between(n, b, a).Count;
        }

        // ------------------------------------------------------------------ insertar (RF-9)

        /// <summary>Inserta el punto entre los dos vértices del tramo; la cota se reparte según las distancias en planta a ellos.</summary>
        public static VertexEdit Insert(CurveLine curve, int segment, XYZ p)
        {
            if (segment < 0 || segment >= SegmentCount(curve)) throw new ArgumentOutOfRangeException(nameof(segment));
            XYZ a = curve.Pts[segment], b = curve.Pts[(segment + 1) % curve.Count];
            double da = CurveGeom.Dist(a, p), db = CurveGeom.Dist(p, b);
            double t = da + db < 1e-12 ? 0.5 : da / (da + db);
            var res = new VertexEdit { Closed = curve.Closed, Added = 1 };
            for (int i = 0; i < curve.Count; i++)
            {
                res.Items.Add(Keep(curve, i));
                if (i == segment) res.Items.Add(new VertexItem { Point = new XYZ(p.X, p.Y, a.Z + (b.Z - a.Z) * t) });
            }
            MarkStraight(res, curve);
            return res;
        }

        // ------------------------------------------------------------------ líneas de rotura: mover, insertar, quitar y unir (spec 050, RF-10 a RF-12)

        /// <summary>Lleva un vértice a otro sitio, con la cota que traiga el punto.</summary>
        public static VertexEdit Move(CurveLine curve, int vertex, XYZ p)
        {
            if (vertex < 0 || vertex >= curve.Count) throw new ArgumentOutOfRangeException(nameof(vertex));
            var res = new VertexEdit { Closed = curve.Closed, Removed = 1, Added = 1 };
            for (int i = 0; i < curve.Count; i++) res.Items.Add(i == vertex ? new VertexItem { Point = p } : Keep(curve, i));
            MarkStraight(res, curve);
            return res;
        }

        /// <summary>Como <see cref="Insert"/>, pero el vértice conserva la cota del punto (en una línea de rotura la cota es la del punto topográfico).</summary>
        public static VertexEdit InsertVertex(CurveLine curve, int segment, XYZ p)
        {
            var res = Insert(curve, segment, p);
            res.Items[segment + 1].Point = p;
            return res;
        }

        public static VertexEdit RemoveAt(CurveLine curve, int vertex)
        {
            if (vertex < 0 || vertex >= curve.Count) throw new ArgumentOutOfRangeException(nameof(vertex));
            if (curve.Count <= (curve.Closed ? 3 : 2))
                throw new InvalidOperationException(curve.Closed ? TooFew : "La polilínea necesita al menos dos vértices.");
            var res = new VertexEdit { Closed = curve.Closed, Removed = 1 };
            for (int i = 0; i < curve.Count; i++) if (i != vertex) res.Items.Add(Keep(curve, i));
            MarkStraight(res, curve);
            return res;
        }

        /// <summary>
        /// Añade otra polilínea abierta que comparta un extremo (en planta, a <paramref name="tolerance"/> o menos). El vértice compartido es el de la
        /// primera. <paramref name="otherBulges"/> (uno por vértice, o null) conserva los arcos de la que se añade.
        /// </summary>
        public static VertexEdit Join(CurveLine curve, IList<XYZ> other, IList<double> otherBulges, double tolerance)
        {
            const string NotJoined = "No se han unido las polilíneas";
            if (curve.Closed || curve.Count < 2 || other == null || other.Count < 2) throw new InvalidOperationException(NotJoined + ": las dos tienen que ser abiertas.");
            XYZ start = curve.Pts[0], end = curve.Pts[curve.Count - 1];
            Func<XYZ, XYZ, bool> touch = (a, b) => CurveGeom.Dist(a, b) <= tolerance;
            int m = other.Count;
            bool atEnd = touch(end, other[0]) || touch(end, other[m - 1]);
            bool reverse;
            if (atEnd) reverse = !touch(end, other[0]);
            else if (touch(start, other[m - 1])) reverse = false;
            else if (touch(start, other[0])) reverse = true;
            else throw new InvalidOperationException(NotJoined + ": no comparten ningún extremo.");

            var pts = reverse ? other.Reverse().ToList() : other.ToList();
            // al dar la vuelta, cada tramo cambia de dueño y el arco de sentido
            Func<int, double> bulge = i => otherBulges == null || i >= m - 1 ? 0 : reverse ? -otherBulges[m - 2 - i] : otherBulges[i];

            var res = new VertexEdit { Added = m - 1 };
            if (!atEnd)
                for (int i = 0; i < m - 1; i++) res.Items.Add(new VertexItem { Point = pts[i], Bulge = bulge(i) });
            for (int i = 0; i < curve.Count; i++) res.Items.Add(Keep(curve, i));
            if (atEnd)
            {
                res.Items[res.Items.Count - 1].Bulge = bulge(0);
                for (int i = 1; i < m; i++) res.Items.Add(new VertexItem { Point = pts[i], Bulge = bulge(i) });
            }
            return res;
        }

        // ------------------------------------------------------------------ comunes

        static VertexItem Keep(CurveLine curve, int i) { return new VertexItem { Source = i, Point = curve.Pts[i] }; }

        static void SetHeights(VertexEdit res, int start, int count, XYZ? before, XYZ? after, double zFirst, double zLast)
        {
            var chain = new List<XYZ>();
            if (before.HasValue) chain.Add(before.Value);
            for (int i = 0; i < count; i++) chain.Add(res.Items[start + i].Point);
            if (after.HasValue) chain.Add(after.Value);
            var along = new double[chain.Count];
            for (int i = 1; i < chain.Count; i++) along[i] = along[i - 1] + CurveGeom.Dist(chain[i - 1], chain[i]);
            double za = before.HasValue ? before.Value.Z : zFirst, zb = after.HasValue ? after.Value.Z : zLast;
            double total = along[chain.Count - 1];
            int offset = before.HasValue ? 1 : 0;
            for (int i = 0; i < count; i++)
            {
                double t = total < 1e-12 ? 0 : along[offset + i] / total;
                var p = res.Items[start + i].Point;
                res.Items[start + i].Point = new XYZ(p.X, p.Y, za + (zb - za) * t);
            }
        }

        /// <summary>En una cerrada el principio es indiferente: se empieza por el vértice conservado de índice más bajo.</summary>
        static void StartAtLowest(VertexEdit res)
        {
            int at = -1;
            for (int i = 0; i < res.Items.Count; i++)
                if (res.Items[i].Source >= 0 && (at < 0 || res.Items[i].Source < res.Items[at].Source)) at = i;
            if (at > 0) res.Items = res.Items.Skip(at).Concat(res.Items.Take(at)).ToList();
        }

        static void MarkStraight(VertexEdit res, CurveLine curve)
        {
            int n = res.Items.Count;
            for (int i = 0; i < n; i++)
            {
                if (i == n - 1 && !res.Closed) { res.Items[i].Straight = false; continue; }
                int a = res.Items[i].Source, b = res.Items[(i + 1) % n].Source;
                bool original = a >= 0 && b >= 0 && (b == a + 1 || (curve.Closed && a == curve.Count - 1 && b == 0));
                res.Items[i].Straight = !original;
            }
        }
    }
}
