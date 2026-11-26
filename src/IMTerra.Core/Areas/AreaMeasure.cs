using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de las áreas (spec 038, RF-5): factores de desmonte y terraplén (1 = sin factor) y superficie mínima.</summary>
    public sealed class AreaOptions
    {
        public double Cut = 1, Fill = 1;
        /// <summary>Superficie mínima (m²) de cada tramo elemental: las áreas menores se descartan, como en el programa de referencia (listado de Ejemplo10, 0,2).</summary>
        public double MinArea = 0.2;
        public AreaOptions() { }
        public AreaOptions(double cut, double fill) { Cut = cut; Fill = fill; }
    }

    /// <summary>Áreas de un perfil de proyecto contra el terreno (spec 038, RF-4 a RF-6).</summary>
    public sealed class ProfileAreas
    {
        /// <summary>Superficie de desmonte y de terraplén entre el terreno y la subrasante, con los factores aplicados (m²).</summary>
        public double Cut, Fill;
        /// <summary>Desmonte repartido por tipo de terreno (suman <see cref="Cut"/>); sin geología todo es roca.</summary>
        public double Earth, Transit, Rock;
        /// <summary>Tierra vegetal: espesor × anchura en planta de la huella del perfil (m²).</summary>
        public double Topsoil;
        /// <summary>Anchura en planta de toda la polilínea de proyecto (m) y de la zona donde la subrasante queda sobre el terreno, la base del terraplén (m).</summary>
        public double PlanWidth, FillBaseWidth;
    }

    /// <summary>Medición de áreas de un perfil de proyecto (spec 038, RF-4 a RF-6).</summary>
    public static class AreaMeasure
    {
        /// <summary>Áreas de desmonte y terraplén entre el terreno y la subrasante, geología, tierra vegetal, anchura en planta y base del terraplén.</summary>
        /// <param name="earth">Espesor de tierra desde el terreno hacia abajo (m).</param>
        /// <param name="transit">Espesor de tránsito bajo la tierra (m); el resto del desmonte es roca.</param>
        /// <param name="topsoil">Espesor de tierra vegetal (m).</param>
        public static ProfileAreas Measure(ProjectProfile p, AreaOptions factors, double earth, double transit, double topsoil)
        {
            if (p == null) throw new ArgumentNullException("p");
            factors = factors ?? new AreaOptions();
            var res = new ProfileAreas { PlanWidth = p.PlanWidth };
            if (p.Terrain.Count == 0 || p.Vertices.Count < 2) return res;
            var ter = p.TerrainLine();
            var poly = p.Polyline(false);
            double x0 = poly[0][0], x1 = poly[poly.Count - 1][0];
            var xs = new SortedSet<double>();
            foreach (var v in poly) xs.Add(v[0]);
            foreach (var t in ter) if (t[0] > x0 && t[0] < x1) xs.Add(t[0]);
            double cut = 0, fill = 0, e = 0, tr = 0, rock = 0, fillBase = 0;
            double? prev = null;
            foreach (double x in xs)
            {
                if (prev.HasValue && x - prev.Value > 1e-12)
                {
                    double a = prev.Value;
                    double d0 = ZAt(ter, a) - ZAtPoly(poly, a, x), d1 = ZAt(ter, x) - ZAtPoly(poly, x, a);
                    double w = x - a;
                    foreach (var piece in Pieces(d0, d1, w))
                    {
                        double s0 = piece[0], s1 = piece[1], sw = piece[2]; // diferencia (terreno menos proyecto) en los extremos y anchura de la pieza
                        double area = (Math.Abs(s0) + Math.Abs(s1)) / 2 * sw;
                        if (s0 + s1 > 0)
                        {
                            if (area < factors.MinArea) continue; // superficie minima por tramo elemental
                            cut += area;
                            e += Clamped(s0, s1, sw, 0, earth);
                            tr += Clamped(s0, s1, sw, earth, earth + transit);
                            rock += Clamped(s0, s1, sw, earth + transit, double.PositiveInfinity);
                        }
                        else
                        {
                            fillBase += sw;
                            if (area >= factors.MinArea) fill += area;
                        }
                    }
                }
                prev = x;
            }
            res.Cut = cut * factors.Cut; res.Fill = fill * factors.Fill;
            res.Earth = e * factors.Cut; res.Transit = tr * factors.Cut; res.Rock = rock * factors.Cut;
            res.FillBaseWidth = fillBase;
            res.Topsoil = topsoil * p.PlanWidth;
            return res;
        }

        public static ProfileAreas Measure(ProjectProfile p, AreaOptions factors)
        {
            return Measure(p, factors, 0, 0, 0);
        }

        /// <summary>Cota del terreno a un desplazamiento (constante fuera de su extensión).</summary>
        internal static double ZAt(List<double[]> ter, double x)
        {
            if (x <= ter[0][0]) return ter[0][1];
            for (int i = 1; i < ter.Count; i++)
                if (ter[i][0] >= x)
                {
                    double u1 = ter[i - 1][0], u2 = ter[i][0];
                    return u2 - u1 < 1e-12 ? ter[i][1] : ter[i - 1][1] + (ter[i][1] - ter[i - 1][1]) * (x - u1) / (u2 - u1);
                }
            return ter[ter.Count - 1][1];
        }

        /// <summary>Cota de la polilínea en x, tomando el tramo que contiene también <paramref name="other"/> (los dos extremos de un tramo vertical dan cotas distintas).</summary>
        static double ZAtPoly(List<double[]> poly, double x, double other)
        {
            double mid = (x + other) / 2;
            for (int i = 0; i < poly.Count - 1; i++)
                if (mid >= poly[i][0] - 1e-12 && mid <= poly[i + 1][0] + 1e-12)
                {
                    double u1 = poly[i][0], u2 = poly[i + 1][0];
                    return u2 - u1 < 1e-12 ? poly[i + 1][1] : poly[i][1] + (poly[i + 1][1] - poly[i][1]) * (x - u1) / (u2 - u1);
                }
            return poly[poly.Count - 1][1];
        }

        /// <summary>Parte un tramo con diferencia lineal d(x) (terreno − proyecto) en piezas de un solo signo: {d al inicio, d al final, anchura}.</summary>
        static List<double[]> Pieces(double d0, double d1, double w)
        {
            var l = new List<double[]>();
            if (d0 * d1 >= 0) { l.Add(new[] { d0, d1, w }); return l; }
            double t = d0 / (d0 - d1), wa = w * t;
            l.Add(new[] { d0, 0, wa });
            l.Add(new[] { 0, d1, w - wa });
            return l;
        }

        /// <summary>∫ (min(max(d, lo), hi) − lo) dx sobre un tramo de anchura w con d lineal de d0 a d1.</summary>
        static double Clamped(double d0, double d1, double w, double lo, double hi)
        {
            if (!(hi > lo)) return 0;
            var ts = new List<double> { 0, 1 };
            foreach (double level in new[] { lo, hi })
                if (!double.IsInfinity(level) && (d0 - level) * (d1 - level) < 0) ts.Add((level - d0) / (d1 - d0));
            ts.Sort();
            double area = 0;
            for (int i = 0; i < ts.Count - 1; i++)
            {
                double ta = ts[i], tb = ts[i + 1];
                if (tb - ta < 1e-15) continue;
                Func<double, double> f = t => Math.Min(Math.Max(d0 + (d1 - d0) * t, lo), hi) - lo;
                area += (f(ta) + f(tb)) / 2 * (tb - ta) * w;
            }
            return area;
        }
    }
}

