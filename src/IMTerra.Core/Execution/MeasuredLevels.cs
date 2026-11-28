using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Cotas medidas sobre la plataforma por PK (spec 041, RF-1 y RF-2): los puntos de un fichero de puntos se proyectan sobre el eje, se descartan los que quedan a más de la distancia
    /// máxima o fuera del tramo del eje, se ordenan por PK, los de un mismo PK (a menos de 1 cm) se promedian y la cota de un PK cualquiera se interpola linealmente entre los dos puntos
    /// que lo rodean, sin extrapolar [APP §56; D-2].
    /// </summary>
    public sealed class MeasuredLevels
    {
        /// <summary>Distancia máxima al eje por defecto (m).</summary>
        public const double DefaultMaxDistance = 5;
        /// <summary>PK que se consideran el mismo punto (m).</summary>
        const double SamePk = 0.01;

        /// <summary>Muestras (PK, cota) ordenadas por PK, tras promediar las de un mismo PK.</summary>
        public readonly List<double[]> Samples = new List<double[]>();
        public readonly List<string> Warnings = new List<string>();
        /// <summary>Puntos del fichero sin cota, a más de la distancia máxima del eje o fuera del tramo del eje.</summary>
        public int NoZ, TooFar, OutsideAxis;
        public int Used { get; private set; }

        public double FirstPk { get { return Samples.Count == 0 ? double.NaN : Samples[0][0]; } }
        public double LastPk { get { return Samples.Count == 0 ? double.NaN : Samples[Samples.Count - 1][0]; } }

        public static MeasuredLevels FromPoints(PlanAxis axis, IEnumerable<PointRecord> points, double maxDistance)
        {
            if (axis == null) throw new ArgumentNullException("axis");
            if (points == null) throw new ArgumentNullException("points");
            if (maxDistance < 0 || double.IsNaN(maxDistance)) throw new ArgumentException("La distancia máxima al eje no puede ser negativa.");
            var res = new MeasuredLevels();
            var found = new List<double[]>();
            foreach (var p in points)
            {
                if (!p.HasZ) { res.NoZ++; continue; }
                var q = AxisQuery.Project(axis, p.X, p.Y);
                if (Math.Abs(q.Excess) > 1e-9) { res.OutsideAxis++; continue; }
                if (Math.Abs(q.Offset) > maxDistance) { res.TooFar++; continue; }
                found.Add(new[] { q.Pk, p.Z });
            }
            found.Sort((a, b) => a[0].CompareTo(b[0]));
            int i = 0;
            while (i < found.Count)
            {
                int j = i + 1;
                double sp = found[i][0], sz = found[i][1];
                while (j < found.Count && found[j][0] - found[j - 1][0] < SamePk) { sp += found[j][0]; sz += found[j][1]; j++; }
                int n = j - i;
                res.Samples.Add(new[] { sp / n, sz / n });
                i = j;
            }
            res.Used = found.Count;
            var inv = CultureInfo.InvariantCulture;
            if (res.NoZ > 0) res.Warnings.Add(res.NoZ + " punto(s) del fichero no tienen cota y se ignoran.");
            if (res.OutsideAxis > 0) res.Warnings.Add(res.OutsideAxis + " punto(s) quedan fuera del tramo del eje y se ignoran.");
            if (res.TooFar > 0) res.Warnings.Add(res.TooFar + " punto(s) están a más de " + maxDistance.ToString("0.###", inv) + " m del eje y se ignoran.");
            return res;
        }

        /// <summary>Cota medida en un PK: interpolación entre las muestras vecinas; NaN fuera del primer y el último punto.</summary>
        public double At(double pk)
        {
            if (Samples.Count == 0 || pk < Samples[0][0] - 1e-9 || pk > Samples[Samples.Count - 1][0] + 1e-9) return double.NaN;
            int lo = 0, hi = Samples.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (Samples[mid][0] <= pk) lo = mid; else hi = mid;
            }
            if (Samples.Count == 1) return Samples[0][1];
            var a = Samples[lo]; var b = Samples[hi];
            double t = (pk - a[0]) / (b[0] - a[0]);
            t = Math.Max(0, Math.Min(1, t));
            return a[1] + (b[1] - a[1]) * t;
        }
    }
}
