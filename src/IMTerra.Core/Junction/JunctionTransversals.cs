using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de los transversales del enlace (spec 032d, RF-6).</summary>
    public sealed class JunctionTransOptions
    {
        /// <summary>Longitud del perfil a izquierda y derecha del eje (m): debe cubrir toda la zona de actuación de la bocina.</summary>
        public double Left = 30, Right = 30;
        /// <summary>Intervalo entre perfiles (m) en recta y en curva; pequeño para la máxima resolución.</summary>
        public double Interval = 2, CurveInterval = 2;
        public CrossEnds Ends = CrossEnds.Cut;
    }

    /// <summary>
    /// Transversales del enlace (spec 032d, RF-6; [REF cap.13 p.8]): cortes normales al eje de la bocina del estado actual de la superficie, de la longitud dada a cada lado y
    /// <b>recortados por las líneas de frontera</b> (polilíneas en planta que delimitan la zona de actuación): a cada lado el perfil acaba en la frontera más cercana al eje,
    /// con un vértice de cota interpolada en el corte.
    /// </summary>
    public static class JunctionTransversals
    {
        public const string NoCut = "El eje de enlace no corta con la superficie";

        /// <summary>Distancias al eje (con signo, + a la derecha) donde la normal en <paramref name="p"/> corta cada frontera; sin las que caen sobre el propio eje.</summary>
        static IEnumerable<double> BoundaryOffsets(AxisPoint p, double left, double right, IEnumerable<IList<double[]>> boundaries)
        {
            double az = AxisMath.GonToRad(p.Azimuth);
            double nx = Math.Cos(az), ny = -Math.Sin(az); // normal hacia la derecha
            double ax = p.X - left * nx, ay = p.Y - left * ny, bx = p.X + right * nx, by = p.Y + right * ny;
            foreach (var poly in boundaries)
                for (int i = 0; i + 1 < poly.Count; i++)
                {
                    double cx = poly[i][0], cy = poly[i][1], dx = poly[i + 1][0], dy = poly[i + 1][1];
                    double rx = bx - ax, ry = by - ay, sx = dx - cx, sy = dy - cy;
                    double den = rx * sy - ry * sx;
                    if (Math.Abs(den) < 1e-12) continue;
                    double t = ((cx - ax) * sy - (cy - ay) * sx) / den, u = ((cx - ax) * ry - (cy - ay) * rx) / den;
                    if (t < 0 || t > 1 || u < 0 || u > 1) continue;
                    double off = -left + t * (left + right);
                    if (Math.Abs(off) > 1e-3) yield return off;
                }
        }

        static double ElevationAt(IList<TraPoint> pts, double offset)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
                if (pts[i].Offset <= offset && offset <= pts[i + 1].Offset)
                {
                    double d = pts[i + 1].Offset - pts[i].Offset;
                    return d < 1e-12 ? pts[i].Elevation : pts[i].Elevation + (pts[i + 1].Elevation - pts[i].Elevation) * (offset - pts[i].Offset) / d;
                }
            return double.NaN;
        }

        /// <summary>Recorta un corte por los límites izquierdo (negativo) y derecho (positivo); añade un vértice en cada límite si el corte lo cubre.</summary>
        public static TraProfile Clip(TraProfile prof, double leftLimit, double rightLimit, string code)
        {
            var res = new TraProfile { Pk = prof.Pk, Skew = prof.Skew };
            var pts = prof.Points.OrderBy(q => q.Offset).ToList();
            if (pts.Count == 0) return res;
            double zl = double.IsInfinity(leftLimit) ? double.NaN : ElevationAt(pts, leftLimit), zr = double.IsInfinity(rightLimit) ? double.NaN : ElevationAt(pts, rightLimit);
            if (!double.IsNaN(zl) && pts[0].Offset < leftLimit - 1e-9) res.Points.Add(new TraPoint { Offset = leftLimit, Elevation = zl, Layer = code });
            foreach (var q in pts)
                if (q.Offset >= leftLimit - 1e-9 && q.Offset <= rightLimit + 1e-9) res.Points.Add(new TraPoint { Offset = q.Offset, Elevation = q.Elevation, Layer = q.Layer });
            if (!double.IsNaN(zr) && pts[pts.Count - 1].Offset > rightLimit + 1e-9) res.Points.Add(new TraPoint { Offset = rightLimit, Elevation = zr, Layer = code });
            return res;
        }

        /// <summary>Transversales del eje de la bocina sobre la superficie, recortados por las fronteras (null o vacío: sin recorte).</summary>
        /// <exception cref="ArgumentException">Datos no válidos o «El eje de enlace no corta con la superficie».</exception>
        public static TraDocument Generate(PlanAxis axis, ISurface surface, JunctionTransOptions o, IList<IList<double[]>> boundaries)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje de la bocina no tiene elementos.");
            if (surface == null) throw new ArgumentException("Falta la superficie.");
            o = o ?? new JunctionTransOptions();
            if (!(o.Left > 0) || !(o.Right > 0)) throw new ArgumentException("La longitud del perfil a izquierda y derecha debe ser positiva.");
            if (!(o.Interval > 0) || o.CurveInterval < 0) throw new ArgumentException("El intervalo entre perfiles debe ser positivo.");
            var gen = new CrossGenOptions { Left = o.Left, Right = o.Right, Ends = o.Ends, Sampling = new CrossSamplerOptions { PkStart = axis.StartPk, PkEnd = axis.EndPk, Interval = o.Interval, CurveInterval = o.CurveInterval > 0 ? o.CurveInterval : o.Interval, Singular = true } };
            var raw = CrossGenerate.Generate(axis, surface, gen);
            if (raw.Profiles.Count == 0) throw new ArgumentException(NoCut + ".");
            var bounds = boundaries == null ? new List<IList<double[]>>() : boundaries.Where(b => b != null && b.Count >= 2).ToList();
            var doc = new TraDocument();
            foreach (var prof in raw.Profiles)
            {
                if (bounds.Count == 0) { doc.Profiles.Add(prof); continue; }
                var p = AxisQuery.PointAt(axis, prof.Pk);
                var offs = BoundaryOffsets(p, o.Left, o.Right, bounds).ToList();
                double ll = offs.Where(v => v < 0).DefaultIfEmpty(double.NegativeInfinity).Max(), rl = offs.Where(v => v > 0).DefaultIfEmpty(double.PositiveInfinity).Min();
                var c = Clip(prof, ll, rl, gen.Code);
                if (c.Points.Count > 0) doc.Profiles.Add(c);
            }
            if (doc.Profiles.Count == 0) throw new ArgumentException(NoCut + " dentro de las fronteras.");
            return doc;
        }

        /// <summary>Escribe los transversales en <c>&lt;segmento&gt;.TRA</c> y los incorpora al segmento de la bocina.</summary>
        public static RoadSegment Save(TraDocument doc, string segmentPath, string axisPath, string surfacePath)
        {
            string full = Path.GetFullPath(segmentPath);
            string folder = Path.GetDirectoryName(full), name = Path.GetFileNameWithoutExtension(full);
            string tra = Path.Combine(folder, name + ".TRA");
            if (!string.IsNullOrWhiteSpace(axisPath)) doc.SetEjePath(axisPath);
            if (!string.IsNullOrWhiteSpace(surfacePath)) doc.SetSurfacePath(surfacePath);
            TraFile.Write(doc, tra, true);
            return JunctionSegment.SetComponent(full, SegmentComponentKind.Transversales, tra);
        }
    }
}
