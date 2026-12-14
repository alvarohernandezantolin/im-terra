using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de los P.K. de un listado de segmento (spec 027b, RF-1).</summary>
    public sealed class SegmentStationOptions
    {
        /// <summary>P.K. inicial y final; un final igual o menor que el inicial es el final del eje.</summary>
        public double PkStart, PkEnd;
        /// <summary>Intervalo en recta (m) y en curva o clotoide; 0 en curva = el de recta. Con 0 en recta no hay intervalo.</summary>
        public double Interval = 10, CurveInterval;
        /// <summary>Añade los puntos singulares: los inicios de los elementos del eje y su final.</summary>
        public bool Singular = true;
        public List<double> Extra = new List<double>();
    }

    /// <summary>
    /// P.K. de un listado de segmento (spec 027b, RF-1): el inicial, cada intervalo desde él (uno en recta y otro en curva), los puntos singulares (inicios
    /// de elemento del eje) [APP §61], los adicionales y el final, ordenados y <b>sin repetidos</b> (el programa de referencia repite el último: D-4).
    /// </summary>
    public static class SegmentStations
    {
        const double Tol = 0.0005;

        sealed class Run { public double From, To; public bool Curve; }

        /// <summary>Tramos seguidos de recta o de curva del eje.</summary>
        static List<Run> Runs(PlanAxis axis)
        {
            var res = new List<Run>();
            foreach (var e in axis.Elements)
            {
                bool curve = e.Kind != AxisKind.Line;
                if (res.Count > 0 && res[res.Count - 1].Curve == curve) { res[res.Count - 1].To = e.Pk + e.Length; continue; }
                res.Add(new Run { From = e.Pk, To = e.Pk + e.Length, Curve = curve });
            }
            return res;
        }

        public static List<StakePk> Build(PlanAxis axis, SegmentStationOptions o, List<string> warnings = null)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            o = o ?? new SegmentStationOptions();
            if (o.Interval < 0 || o.CurveInterval < 0) throw new ArgumentException("El intervalo no puede ser negativo.");
            if (o.Interval == 0 && !o.Singular && (o.Extra == null || o.Extra.Count == 0)) throw new ArgumentException("Elija un intervalo, los puntos singulares o algún P.K. adicional.");
            double p0 = Math.Max(o.PkStart, axis.StartPk);
            double p1 = o.PkEnd > o.PkStart ? Math.Min(o.PkEnd, axis.EndPk) : axis.EndPk;
            if (!(p1 > p0 - Tol)) throw new ArgumentException("El P.K. final debe ser mayor que el inicial.");

            var list = new List<StakePk> { new StakePk { Pk = p0 }, new StakePk { Pk = p1 } };
            if (o.Interval > 0)
            {
                double curve = o.CurveInterval > 0 ? o.CurveInterval : o.Interval;
                if (Math.Abs(curve - o.Interval) < 1e-9)
                    for (int k = 1; p0 + k * o.Interval < p1 - Tol; k++) list.Add(new StakePk { Pk = p0 + k * o.Interval });
                else
                {
                    // recta: la rejilla desde el P.K. inicial; curva: la rejilla desde el inicio de cada tramo curvo (sin observar en el programa de referencia)
                    var runs = Runs(axis);
                    foreach (var r in runs.Where(x => !x.Curve))
                        for (int k = 1; p0 + k * o.Interval < Math.Min(p1, r.To) - Tol; k++)
                            if (p0 + k * o.Interval >= r.From - Tol) list.Add(new StakePk { Pk = p0 + k * o.Interval });
                    foreach (var r in runs.Where(x => x.Curve))
                    {
                        double a = Math.Max(r.From, p0);
                        for (int k = 0; a + k * curve < Math.Min(p1, r.To) - Tol; k++)
                            if (a + k * curve > p0 + Tol) list.Add(new StakePk { Pk = a + k * curve });
                    }
                }
            }
            if (o.Singular)
            {
                foreach (var e in axis.Elements)
                    if (e.Pk >= p0 - Tol && e.Pk <= p1 + Tol) list.Add(new StakePk { Pk = e.Pk, Singular = true });
                if (Math.Abs(p1 - axis.EndPk) <= Tol) list.Add(new StakePk { Pk = axis.EndPk, Singular = true });
            }
            if (o.Extra != null)
                foreach (double pk in o.Extra)
                {
                    if (pk >= p0 - Tol && pk <= p1 + Tol) list.Add(new StakePk { Pk = pk });
                    else if (warnings != null) warnings.Add("El P.K. adicional " + pk.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " queda fuera del rango: se omite.");
                }

            // sin repetidos: de cada grupo a menos de la tolerancia se queda el singular (su P.K. es el exacto del eje)
            list.Sort((a, b) => a.Pk.CompareTo(b.Pk));
            var res = new List<StakePk>();
            foreach (var s in list)
            {
                if (res.Count > 0 && s.Pk - res[res.Count - 1].Pk <= Tol)
                {
                    if (s.Singular && !res[res.Count - 1].Singular) res[res.Count - 1] = s;
                    continue;
                }
                res.Add(s);
            }
            return res;
        }
    }
}
