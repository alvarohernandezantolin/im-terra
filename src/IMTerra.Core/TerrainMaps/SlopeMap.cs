using System;

namespace IMTerra.Core
{
    /// <summary>Dirección en la que se mide la pendiente.</summary>
    public enum SlopeDirection { Max, NorthSouth, SouthNorth, EastWest, WestEast, Custom }

    /// <summary>Opciones del mapa de pendientes (spec 023, RF-4 y RF-4b).</summary>
    public sealed class SlopeMapOptions
    {
        public SlopeDirection Direction = SlopeDirection.Max;
        /// <summary>Con <see cref="SlopeDirection.Custom"/>: vector de la dirección y el sentido (de un punto al otro); no tiene que ser unitario.</summary>
        public double DirX, DirY;
        /// <summary>Solo cuenta la dirección, no el sentido: se usa el valor absoluto de la pendiente.</summary>
        public bool IgnoreSign;
        /// <summary>«Aplicar rango»: lo que quede fuera de [RangeMin, RangeMax] (en % y con signo) queda sin color.</summary>
        public bool ApplyRange;
        public double RangeMin, RangeMax;
        /// <summary>Paleta de las pendientes positivas (y de la pendiente máxima).</summary>
        public Palette Positive;
        /// <summary>Paleta de las pendientes negativas (con una dirección). Si es nula se usa <see cref="Positive"/> con el valor absoluto.</summary>
        public Palette Negative;
    }

    /// <summary>Resultado del mapa de pendientes: una clase por triángulo.</summary>
    public sealed class SlopeResult
    {
        /// <summary>Pendiente en % del triángulo (con signo si hay dirección; NaN si el triángulo es degenerado; del orden de 10¹⁴ si es vertical).</summary>
        public double[] Slope;
        /// <summary>Índice del intervalo; −1 = sin color (fuera de paleta, de rango, vertical o degenerado).</summary>
        public int[] Class;
        /// <summary>Verdadero si el color sale de la paleta de negativas.</summary>
        public bool[] IsNegative;
        public int Uncolored;
    }

    /// <summary>
    /// Mapa de pendientes por triángulo (spec 023, RF-4): <c>100·|∇z|</c> del plano de cada triángulo ([APP] el programa de referencia, §27). Con una dirección, la pendiente lleva
    /// signo y es positiva si el terreno <b>sube</b> en esa dirección. Los triángulos fuera de la paleta (por ejemplo ≥ 100 % con la paleta por
    /// defecto) quedan sin color y se cuentan.
    /// </summary>
    public static class SlopeMap
    {
        public static SlopeResult Compute(TerrainTriangles t, SlopeMapOptions o)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (o == null) throw new ArgumentNullException(nameof(o));
            if (o.Positive == null) throw new ArgumentException("Falta la paleta de pendientes.");
            double ux = 0, uy = 0;
            switch (o.Direction)
            {
                case SlopeDirection.NorthSouth: uy = -1; break;
                case SlopeDirection.SouthNorth: uy = 1; break;
                case SlopeDirection.EastWest: ux = -1; break;
                case SlopeDirection.WestEast: ux = 1; break;
                case SlopeDirection.Custom:
                    double l = Math.Sqrt(o.DirX * o.DirX + o.DirY * o.DirY);
                    if (l == 0) throw new ArgumentException("La dirección designada no tiene longitud.");
                    ux = o.DirX / l; uy = o.DirY / l; break;
            }
            int n = t.Count;
            var res = new SlopeResult { Slope = new double[n], Class = new int[n], IsNegative = new bool[n] };
            for (int i = 0; i < n; i++)
            {
                double s;
                if (!t.Gradient(i, out double gx, out double gy)) s = double.NaN;
                else if (o.Direction == SlopeDirection.Max) s = 100 * Math.Sqrt(gx * gx + gy * gy);
                else s = 100 * (gx * ux + gy * uy);
                res.Slope[i] = s;
                int cls = -1; bool neg = false;
                if (!double.IsNaN(s))
                {
                    double v = o.IgnoreSign ? Math.Abs(s) : s;
                    bool inRange = !o.ApplyRange || (v >= o.RangeMin && v <= o.RangeMax);
                    if (inRange)
                    {
                        if (o.Negative == null) cls = o.Positive.Classify(Math.Abs(v));
                        else if (v >= 0) cls = o.Positive.Classify(v);
                        else { cls = o.Negative.Classify(v); neg = true; }
                    }
                }
                res.Class[i] = cls; res.IsNegative[i] = neg;
                if (cls < 0) res.Uncolored++;
            }
            return res;
        }

        /// <summary>Color del triángulo <paramref name="i"/> según el resultado, o −1.</summary>
        public static int ColorOf(SlopeResult r, SlopeMapOptions o, int i)
        {
            int c = r.Class[i];
            if (c < 0) return -1;
            return (r.IsNegative[i] ? o.Negative : o.Positive).Intervals[c].Color;
        }
    }
}
