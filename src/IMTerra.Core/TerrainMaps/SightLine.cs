using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Un tramo continuo de la línea de visibilidad con el mismo estado.</summary>
    public sealed class SightRun
    {
        public bool Visible;
        /// <summary>Puntos del tramo sobre el terreno (con su cota).</summary>
        public List<XYZ> Points = new List<XYZ>();
    }

    /// <summary>
    /// Línea de visibilidad entre un observador y un destino (spec 023, RF-9; método de diseño propio, D-C: el programa de referencia no se observó).
    /// La línea se divide en segmentos del <b>intervalo de discretización</b> y cada segmento es visible si el rayo desde el ojo del observador
    /// (cota del terreno + altura) no queda por debajo de la superficie interpolada en ningún extremo de segmento entre el observador y el final del segmento.
    /// Los segmentos fuera de la superficie se omiten. El resultado son tramos continuos visibles y no visibles, listos para dibujar con dos colores.
    /// </summary>
    public static class SightLine
    {
        /// <summary>Intervalo de discretización mínimo (m).</summary>
        public const double MinInterval = 0.1;

        public static List<SightRun> Compute(ISurface s, double ox, double oy, double eyeHeight, double tx, double ty, double interval, double targetHeight = 0)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (!(interval >= MinInterval)) throw new ArgumentOutOfRangeException(nameof(interval), "El intervalo de discretización debe ser de al menos " + MinInterval.ToString(System.Globalization.CultureInfo.InvariantCulture) + " m.");
            if (!s.TryGetZ(ox, oy, out double ground)) throw new ArgumentException("El observador queda fuera de la superficie.");
            double len = Math.Sqrt((tx - ox) * (tx - ox) + (ty - oy) * (ty - oy));
            var runs = new List<SightRun>();
            if (len == 0) return runs;
            double z0 = ground + eyeHeight;
            int n = (int)Math.Ceiling(len / interval - 1e-9);
            double maxSlope = double.NegativeInfinity;
            SightRun cur = null;
            for (int i = 1; i <= n; i++)
            {
                double d = i == n ? len : i * interval;
                double x = ox + (tx - ox) * d / len, y = oy + (ty - oy) * d / len;
                if (!s.TryGetZ(x, y, out double z)) { cur = null; continue; }     // fuera de la superficie: se corta el tramo
                double slope = (z + (i == n ? targetHeight : 0) - z0) / d;
                bool visible = slope >= maxSlope;
                maxSlope = Math.Max(maxSlope, (z - z0) / d);
                if (cur == null || cur.Visible != visible)
                {
                    var prev = cur;
                    cur = new SightRun { Visible = visible };
                    // el tramo nuevo empieza donde acabó el anterior, para que la línea sea continua
                    if (prev != null && prev.Points.Count > 0) cur.Points.Add(prev.Points[prev.Points.Count - 1]);
                    else
                    {
                        double dp = (i - 1) * interval;
                        double px = ox + (tx - ox) * dp / len, py = oy + (ty - oy) * dp / len;
                        if (i == 1) cur.Points.Add(new XYZ(ox, oy, ground));
                        else if (s.TryGetZ(px, py, out double pz)) cur.Points.Add(new XYZ(px, py, pz));
                    }
                    runs.Add(cur);
                }
                cur.Points.Add(new XYZ(x, y, z));
            }
            return runs;
        }
    }
}
