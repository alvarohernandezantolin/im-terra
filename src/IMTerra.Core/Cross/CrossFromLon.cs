using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Longitudinal → transversales (spec 034c, RF-1; Funciones_probadas §45.1). PK: múltiplos del intervalo desde el PK inicial hasta el final y, con
    /// puntos singulares, todos los vértices del <c>.LON</c>. Distancias: desde el borde izquierdo cada intervalo, el eje (código <c>Eje</c>) y desde el
    /// eje hacia la derecha cada intervalo y el borde derecho. Cota = la del longitudinal + pendiente × distancia (la pendiente sube hacia fuera del eje).
    /// </summary>
    public static class CrossFromLon
    {
        const double Eps = 1e-9;

        public static TraDocument Convert(LonDocument lon, LonConvOptions o)
        {
            if (lon == null || lon.Points.Count == 0) throw new ArgumentException("El longitudinal no tiene puntos.");
            if (o.PkInterval < 0 || o.VertexInterval < 0) throw new ArgumentException("Los intervalos no pueden ser negativos.");
            if (o.LeftWidth < 0 || o.RightWidth < 0) throw new ArgumentException("Las anchuras no pueden ser negativas.");
            if (Math.Abs(o.LeftSlope) > 100 || Math.Abs(o.RightSlope) > 100) throw new ArgumentException("La pendiente no puede superar el 100 %.");
            var pts = lon.Points.OrderBy(p => p.Pk).ToList();
            double first = pts[0].Pk, last = pts[pts.Count - 1].Pk;
            var pks = new List<double>();
            if (o.PkInterval > 0)
                for (int n = 0; first + n * o.PkInterval <= last + Eps; n++) pks.Add(first + n * o.PkInterval);
            if (o.Singular) pks.AddRange(pts.Select(p => p.Pk));
            if (pks.Count == 0) throw new ArgumentException("No hay ningún PK: indique un intervalo o use los puntos singulares.");
            pks.Sort();
            var doc = new TraDocument();
            double prev = double.NaN;
            foreach (double pk in pks)
            {
                if (!double.IsNaN(prev) && pk - prev < 1e-6) continue;
                prev = pk;
                double z = ElevationAt(pts, pk);
                var prof = new TraProfile { Pk = pk };
                if (o.LeftWidth > 0)
                    for (int k = 0; ; k++)
                    {
                        double d = -o.LeftWidth + (o.VertexInterval > 0 ? k * o.VertexInterval : 0);
                        if (d > -Eps) break;
                        prof.Points.Add(new TraPoint { Offset = d, Elevation = z + o.LeftSlope / 100 * -d });
                        if (o.VertexInterval <= 0) break;
                    }
                prof.Points.Add(new TraPoint { Offset = 0, Elevation = z, Layer = o.AxisCode });
                if (o.RightWidth > 0)
                {
                    if (o.VertexInterval > 0)
                        for (int k = 1; k * o.VertexInterval < o.RightWidth - Eps; k++)
                            prof.Points.Add(new TraPoint { Offset = k * o.VertexInterval, Elevation = z + o.RightSlope / 100 * k * o.VertexInterval });
                    prof.Points.Add(new TraPoint { Offset = o.RightWidth, Elevation = z + o.RightSlope / 100 * o.RightWidth });
                }
                doc.Profiles.Add(prof);
            }
            return doc;
        }

        /// <summary>Cota del longitudinal en un PK (lineal entre vértices; con un solo vértice, su cota).</summary>
        public static double ElevationAt(IList<LonPoint> pts, double pk)
        {
            if (pts.Count == 1) return pts[0].Elevation;
            if (pk <= pts[0].Pk) return pts[0].Elevation;
            for (int i = 1; i < pts.Count; i++)
                if (pk <= pts[i].Pk)
                {
                    double dp = pts[i].Pk - pts[i - 1].Pk;
                    if (dp < 1e-12) return pts[i].Elevation;
                    return pts[i - 1].Elevation + (pts[i].Elevation - pts[i - 1].Elevation) * (pk - pts[i - 1].Pk) / dp;
                }
            return pts[pts.Count - 1].Elevation;
        }
    }
}
