using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Conversión planas ↔ proyectadas como homotecia de factor constante centrada en un origen (spec 024, RF-6, D-E). La cota no cambia.</summary>
    public static class ScaleHomothety
    {
        public const double UtmK0 = 0.9996;
        public const double MeanRadius = 6371000.0;

        /// <summary>Factor de escala UTM aproximado a la distancia al meridiano central (E − 500 000): k = 0,9996·(1 + d²/(2R²)).</summary>
        public static double UtmFactor(double easting)
        {
            double d = easting - 500000.0;
            return UtmK0 * (1 + d * d / (2 * MeanRadius * MeanRadius));
        }

        /// <summary>Centroide (media) en planta; error «Imposible calcular centroide» si no hay puntos.</summary>
        public static XYZ Centroid(IEnumerable<XYZ> points)
        {
            double sx = 0, sy = 0; int n = 0;
            foreach (var p in points) { if (double.IsNaN(p.X) || double.IsNaN(p.Y)) continue; sx += p.X; sy += p.Y; n++; }
            if (n == 0) throw new InvalidOperationException("Imposible calcular centroide.");
            return new XYZ(sx / n, sy / n, 0);
        }

        /// <summary>
        /// La homotecia como <see cref="LocalTransform"/> (Helmert 2D con giro 0): proyectadas = origen + k·(plana − origen). Con <paramref name="toProjected"/> falso se aplica 1/k.
        /// Al ser una semejanza sirve también para círculos, textos y bloques.
        /// </summary>
        public static LocalTransform AsTransform(double originX, double originY, double factor, bool toProjected = true)
        {
            if (double.IsNaN(factor) || double.IsInfinity(factor) || factor <= 0) throw new ArgumentOutOfRangeException("factor", "El factor de escala debe ser mayor que 0.");
            double k = toProjected ? factor : 1.0 / factor;
            var t = new LocalTransform(TransformMethod.Helmert2D);
            t.P[0] = originX * (1 - k); t.P[1] = originY * (1 - k); t.P[2] = k; t.P[3] = 0;
            return t;
        }

        public static XYZ Apply(XYZ p, double originX, double originY, double factor, bool toProjected = true)
        {
            return AsTransform(originX, originY, factor, toProjected).Apply(p);
        }
    }
}
