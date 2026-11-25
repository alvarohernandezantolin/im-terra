using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Fronteras de la cubicación por perfiles (spec 036, RF-6): polilíneas cerradas en planta que limitan la superficie de cada corte [REF cap. 17 p. 534]. El corte de un P.K. es la
    /// perpendicular al eje; sus tramos interiores a las fronteras dan la distancia mínima y máxima (positiva a la derecha del eje) a la que se calcula la superficie.
    /// </summary>
    public static class CrossVolumeBoundary
    {
        /// <summary>Longitud de la perpendicular que se corta con las fronteras (m a cada lado).</summary>
        public const double Reach = 5000;

        /// <summary>Distancias de los cruces de la perpendicular con un polígono (ordenadas).</summary>
        static List<double> Crossings(double px, double py, double rx, double ry, IList<double[]> poly)
        {
            var res = new List<double>();
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % n];
                // recta P + s·r con r unitario; segmento A→B
                double ex = b[0] - a[0], ey = b[1] - a[1];
                double den = rx * ey - ry * ex;
                if (Math.Abs(den) < 1e-12) continue;
                double s = ((a[0] - px) * ey - (a[1] - py) * ex) / den;
                double t = ((a[0] - px) * ry - (a[1] - py) * rx) / den;
                if (t >= 0 && t < 1 && Math.Abs(s) <= Reach) res.Add(s);
            }
            res.Sort();
            return res;
        }

        /// <summary>
        /// Distancias (mínima, máxima) a cada lado del eje en <paramref name="pk"/> dentro de las fronteras: la envolvente de los tramos interiores de todas ellas; si el corte no
        /// entra en ninguna, un intervalo vacío (no hay superficie). <c>null</c> si no hay fronteras.
        /// </summary>
        public static double[] Limits(PlanAxis axis, IList<IList<double[]>> polygons, double pk)
        {
            if (polygons == null || polygons.Count == 0) return null;
            var ap = AxisQuery.PointAt(axis, pk);
            double az = AxisMath.GonToRad(ap.Azimuth);
            double rx = Math.Cos(az), ry = -Math.Sin(az);            // derecha del eje
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            foreach (var poly in polygons)
            {
                if (poly.Count < 3) continue;
                var c = Crossings(ap.X, ap.Y, rx, ry, poly);
                for (int i = 0; i + 1 < c.Count; i += 2) { lo = Math.Min(lo, c[i]); hi = Math.Max(hi, c[i + 1]); }
            }
            return double.IsInfinity(lo) ? new[] { 0.0, 0.0 } : new[] { lo, hi };
        }

        /// <summary>Función de límites para <see cref="CrossVolumeOptions.Limits"/>.</summary>
        public static Func<double, double[]> LimitFunction(PlanAxis axis, IList<IList<double[]>> polygons)
        {
            if (polygons == null || polygons.Count == 0 || axis == null) return null;
            return pk => Limits(axis, polygons, pk);
        }
    }
}
