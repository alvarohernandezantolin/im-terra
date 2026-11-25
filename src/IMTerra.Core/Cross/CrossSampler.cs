using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Opciones del muestreo de PK de los transversales (spec 034a, RF-1).</summary>
    public sealed class CrossSamplerOptions
    {
        public double PkStart, PkEnd;
        /// <summary>Intervalo en recta (m); 0 = sin intervalo.</summary>
        public double Interval = 2;
        /// <summary>Intervalo dentro de las curvas y clotoides (m); 0 = el mismo que en recta.</summary>
        public double CurveInterval = 2;
        /// <summary>Añade los límites de cada elemento del eje.</summary>
        public bool Singular = true;
        /// <summary>PK concretos (fichero de distancias); pueden ser null.</summary>
        public IList<double> Distances;
    }

    /// <summary>
    /// PK de los cortes (spec 034a, RF-1). Regla deducida de el programa de referencia (<c>Funciones_probadas.md</c> §43.1): PK inicial y final;
    /// en recta, PK inicial + n × intervalo; dentro de curvas (interior de un arco o una clotoide), PK inicial + m × intervalo en curvas;
    /// más los límites de cada elemento del eje. La malla no se reinicia tras un punto singular.
    /// </summary>
    public static class CrossSampler
    {
        const double Eps = 1e-6;

        /// <summary>PK ordenados y sin repetidos (tolerancia 1 µm) de los cortes entre <c>PkStart</c> y <c>PkEnd</c>.</summary>
        /// <exception cref="ArgumentException">Rango no válido o intervalos negativos.</exception>
        public static List<double> Stations(PlanAxis axis, CrossSamplerOptions o)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (double.IsNaN(o.PkStart) || double.IsNaN(o.PkEnd) || !(o.PkEnd > o.PkStart)) throw new ArgumentException("El PK final debe ser mayor que el inicial.");
            if (o.Interval < 0 || o.CurveInterval < 0) throw new ArgumentException("Los intervalos no pueden ser negativos.");
            double a = Math.Max(o.PkStart, axis.StartPk), b = Math.Min(o.PkEnd, axis.EndPk);
            if (!(b > a)) throw new ArgumentException("El rango de PK queda fuera del eje.");
            double ini = o.PkStart;
            double ci = o.CurveInterval > 0 ? o.CurveInterval : o.Interval;

            var res = new List<double> { a, b };
            if (o.Interval > 0)
                for (int n = 0; ini + n * o.Interval <= b + Eps; n++)
                {
                    double p = ini + n * o.Interval;
                    if (p >= a - Eps && !InCurve(axis, p)) res.Add(p);
                }
            if (ci > 0)
                for (int m = 0; ini + m * ci <= b + Eps; m++)
                {
                    double p = ini + m * ci;
                    if (p >= a - Eps && InCurve(axis, p)) res.Add(p);
                }
            if (o.Singular)
                foreach (var e in axis.Elements)
                {
                    if (e.Pk >= a - Eps && e.Pk <= b + Eps) res.Add(e.Pk);
                    if (e.EndPk >= a - Eps && e.EndPk <= b + Eps) res.Add(e.EndPk);
                }
            if (o.Distances != null)
                foreach (double d in o.Distances) if (d >= a - Eps && d <= b + Eps) res.Add(d);

            res.Sort();
            var outList = new List<double>();
            foreach (double p in res)
            {
                double q = Math.Min(Math.Max(p, a), b);
                if (outList.Count == 0 || q - outList[outList.Count - 1] > Eps) outList.Add(q);
            }
            return outList;
        }

        /// <summary>Un PK está «en curva» si cae en el interior de un arco o de una clotoide (no en su límite).</summary>
        static bool InCurve(PlanAxis axis, double pk)
        {
            foreach (var e in axis.Elements)
                if (e.Kind != AxisKind.Line && pk > e.Pk + Eps && pk < e.EndPk - Eps) return true;
            return false;
        }
    }
}
