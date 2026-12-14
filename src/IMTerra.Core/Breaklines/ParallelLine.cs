using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>De dónde sale la cota de la desplazada paralela.</summary>
    public enum ParallelHeights { Repeat, Shift, Constant, Slope, Manual, Codes }

    public sealed class ParallelOptions
    {
        /// <summary>A la izquierda del sentido de la línea base.</summary>
        public bool Left;
        /// <summary>Separaciones al principio y al final (iguales si no se usa «Extremos»); el signo no cuenta.</summary>
        public double StartSeparation, EndSeparation;
        public ParallelHeights Heights = ParallelHeights.Repeat;
        /// <summary>Incremento (Shift), cota (Constant) o pendiente en % (Slope).</summary>
        public double Value;
        /// <summary>Manual: una cota por vértice de la base; <c>NaN</c> deja la original.</summary>
        public IList<double> Manual;
        /// <summary>Por códigos: el código del punto de cada vértice de la base; su número es un incremento en centímetros.</summary>
        public IList<string> Codes;
        /// <summary>El inglete que se aleje más de estas veces la separación se achaflana (decisión D-5).</summary>
        public double MiterLimit = 10;
    }

    public sealed class ParallelResult
    {
        public List<XYZ> Points = new List<XYZ>();
        public bool Closed;
        /// <summary>Para cada vértice del resultado, el de la línea base del que sale.</summary>
        public List<int> Source = new List<int>();
        public int Bevels;
        /// <summary>Por códigos: vértices sin número en el código, que conservan la cota.</summary>
        public int WithoutNumber;
    }

    /// <summary>«Desplazada paralela» de una línea de rotura (spec 050, RF-7 y RF-8): esquinas en inglete y separación que puede variar de un extremo a otro.</summary>
    public static class ParallelLine
    {
        const double Same = 1e-6;

        /// <summary>Si <paramref name="side"/> queda a la izquierda del tramo más cercano.</summary>
        public static bool IsLeft(IList<XYZ> baseLine, bool closed, XYZ side)
        {
            var line = new CurveLine(Distinct(baseLine, closed).Select(i => baseLine[i]), closed);
            if (line.Count < 2) return true;
            int s = CurveVertexEdit.NearestSegment(line, side);
            XYZ a = line.Pts[s], b = line.Pts[(s + 1) % line.Count];
            return (b.X - a.X) * (side.Y - a.Y) - (b.Y - a.Y) * (side.X - a.X) > 0;
        }

        public static ParallelResult Build(IList<XYZ> vertices, bool closed, ParallelOptions options)
        {
            var o = options ?? new ParallelOptions();
            var keep = Distinct(vertices, closed);
            int n = keep.Count;
            if (n < 2) throw new InvalidOperationException("La línea base no tiene longitud en planta.");
            if (n < 3) closed = false;
            var pts = keep.Select(i => vertices[i]).ToList();

            // separación de cada vértice, repartida por la longitud recorrida
            var along = new double[n];
            for (int i = 1; i < n; i++) along[i] = along[i - 1] + CurveGeom.Dist(pts[i - 1], pts[i]);
            double total = along[n - 1];
            double from = Math.Abs(o.StartSeparation), to = Math.Abs(o.EndSeparation);
            var sep = along.Select(d => from + (to - from) * d / total).ToArray();

            double side = o.Left ? 1 : -1;
            int segments = closed ? n : n - 1;
            var starts = new XYZ[segments];
            var ends = new XYZ[segments];
            for (int k = 0; k < segments; k++)
            {
                int j = (k + 1) % n;
                double dx = pts[j].X - pts[k].X, dy = pts[j].Y - pts[k].Y, len = Math.Sqrt(dx * dx + dy * dy);
                double nx = -dy / len * side, ny = dx / len * side;
                starts[k] = new XYZ(pts[k].X + nx * sep[k], pts[k].Y + ny * sep[k], 0);
                ends[k] = new XYZ(pts[j].X + nx * sep[j], pts[j].Y + ny * sep[j], 0);
            }

            var res = new ParallelResult { Closed = closed };
            for (int i = 0; i < n; i++)
            {
                double z = Height(o, vertices[keep[i]].Z, keep[i], sep[i], res);
                Action<XYZ> add = p => { res.Points.Add(new XYZ(p.X, p.Y, z)); res.Source.Add(keep[i]); };
                if (!closed && i == 0) { add(starts[0]); continue; }
                if (!closed && i == n - 1) { add(ends[segments - 1]); continue; }
                int before = (i - 1 + segments) % segments, after = i % segments;
                XYZ a0 = starts[before], a1 = ends[before], b0 = starts[after], b1 = ends[after];
                double rx = a1.X - a0.X, ry = a1.Y - a0.Y, sx = b1.X - b0.X, sy = b1.Y - b0.Y;
                double den = rx * sy - ry * sx;
                double size = Math.Sqrt((rx * rx + ry * ry) * (sx * sx + sy * sy));
                if (Math.Abs(den) <= 1e-9 * size)
                {
                    // alineados: un vértice; si la línea se da la vuelta, dos
                    add(a1);
                    if (rx * sx + ry * sy < 0 && CurveGeom.Dist(a1, b0) > Same) { add(b0); res.Bevels++; }
                    continue;
                }
                double t = ((b0.X - a0.X) * sy - (b0.Y - a0.Y) * sx) / den;
                var corner = new XYZ(a0.X + rx * t, a0.Y + ry * t, 0);
                if (CurveGeom.Dist(corner, pts[i]) > o.MiterLimit * sep[i] + Same) { add(a1); add(b0); res.Bevels++; }
                else add(corner);
            }
            return res;
        }

        static double Height(ParallelOptions o, double original, int vertex, double separation, ParallelResult res)
        {
            switch (o.Heights)
            {
                case ParallelHeights.Shift: return original + o.Value;
                case ParallelHeights.Constant: return o.Value;
                case ParallelHeights.Slope: return original + o.Value / 100.0 * separation;
                case ParallelHeights.Manual:
                    return o.Manual != null && vertex < o.Manual.Count && !double.IsNaN(o.Manual[vertex]) ? o.Manual[vertex] : original;
                case ParallelHeights.Codes:
                    double cm;
                    if (o.Codes != null && vertex < o.Codes.Count && NumberIn(o.Codes[vertex], out cm)) return original + cm / 100.0;
                    res.WithoutNumber++;
                    return original;
                default: return original;
            }
        }

        /// <summary>El primer trozo del código (separado por comas o espacios) que es un número.</summary>
        static bool NumberIn(string code, out double value)
        {
            value = 0;
            foreach (string part in (code ?? "").Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                if (double.TryParse(part, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)) return true;
            return false;
        }

        /// <summary>Índices de los vértices sin los repetidos en planta seguidos.</summary>
        static List<int> Distinct(IList<XYZ> v, bool closed)
        {
            var res = new List<int>();
            for (int i = 0; i < v.Count; i++) if (res.Count == 0 || CurveGeom.Dist(v[res[res.Count - 1]], v[i]) > Same) res.Add(i);
            if (closed && res.Count > 1 && CurveGeom.Dist(v[res[0]], v[res[res.Count - 1]]) <= Same) res.RemoveAt(res.Count - 1);
            return res;
        }
    }
}
