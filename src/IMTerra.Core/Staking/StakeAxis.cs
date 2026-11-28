using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Lado del eje en que se replantea el desplazamiento (el valor se da en absoluto) [APP §57].</summary>
    public enum StakeSide { Left, Right, Both }

    /// <summary>Un PK del replanteo; <see cref="Singular"/> si es el inicio de un elemento del eje (se marca con <c>*</c>).</summary>
    public sealed class StakePk
    {
        public double Pk;
        public bool Singular;
    }

    /// <summary>Cálculo de replanteo sobre un eje (spec 027a, RF-5 a RF-7).</summary>
    public static class StakeAxis
    {
        const double Tol = 0.0005;

        /// <summary>
        /// PK de replanteo: el inicial, cada <paramref name="interval"/> desde él, el final y, con <paramref name="singular"/>, el inicio de cada elemento del eje
        /// dentro del rango. No se funden los coincidentes: el singular va delante del PK regular igual [APP §57].
        /// </summary>
        public static List<StakePk> Pks(PlanAxis axis, double pk0, double pk1, double interval, bool singular)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (double.IsNaN(pk0) || double.IsNaN(pk1)) throw new ArgumentException("P.K. no válido.");
            if (!(interval > 0)) throw new ArgumentException("Intervalo inválido: debe ser mayor que 0.");
            if (pk0 < axis.StartPk - Tol || pk0 > axis.EndPk + Tol) throw new ArgumentException("P.K. inicial incorrecto: queda fuera del eje (" + axis.StartPk.ToString("0.000") + " a " + axis.EndPk.ToString("0.000") + ").");
            if (pk1 < axis.StartPk - Tol || pk1 > axis.EndPk + Tol) throw new ArgumentException("P.K. final incorrecto: queda fuera del eje (" + axis.StartPk.ToString("0.000") + " a " + axis.EndPk.ToString("0.000") + ").");
            if (pk1 < pk0) throw new ArgumentException("El P.K. final no puede ser menor que el inicial.");

            var regular = new List<double>();
            for (int k = 0; ; k++)
            {
                double p = pk0 + k * interval;
                if (p >= pk1 - 1e-9) break;
                regular.Add(p);
            }
            regular.Add(pk1);

            var sing = new List<double>();
            if (singular)
                foreach (var e in axis.Elements)
                    if (e.Pk >= pk0 - Tol && e.Pk <= pk1 + Tol) sing.Add(e.Pk);

            var res = new List<StakePk>(regular.Count + sing.Count);
            int i = 0, j = 0;
            while (i < sing.Count || j < regular.Count)
            {
                if (j >= regular.Count || (i < sing.Count && sing[i] <= regular[j] + 1e-6)) res.Add(new StakePk { Pk = sing[i++], Singular = true });
                else res.Add(new StakePk { Pk = regular[j++] });
            }
            return res;
        }

        /// <summary>Desplazamientos con signo (izquierda negativo, derecha positivo) del lado elegido; con «Ambos» primero el de la izquierda.</summary>
        public static List<double> Offsets(double value, StakeSide side)
        {
            double d = Math.Abs(value);
            var l = new List<double>();
            if (side == StakeSide.Left || side == StakeSide.Both) l.Add(-d == 0 ? 0 : -d);
            if (side == StakeSide.Right || side == StakeSide.Both) l.Add(d);
            return l;
        }
    }
}
