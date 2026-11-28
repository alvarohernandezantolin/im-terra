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

    /// <summary>Punto de replanteo sobre un eje: PK y desplazamiento, coordenadas, azimut y radio (con signo) del eje en ese PK y código.</summary>
    public sealed class StakePoint
    {
        public string Name = "";
        public double Pk, Offset, X, Y;
        /// <summary>Cota; NaN si no hay (sin segmento el programa de referencia escribe 0).</summary>
        public double Z = double.NaN;
        /// <summary>
        /// Azimut (gon) de la perpendicular que va del punto al eje, como lo da el programa de referencia: el del eje más 100 a la izquierda (desplazamiento negativo),
        /// menos 100 a la derecha y el del eje con desplazamiento 0 [APP §57].
        /// </summary>
        public double Azimuth;
        /// <summary>Azimut (gon) del eje en el PK.</summary>
        public double AxisAzimuth;
        /// <summary>Radio con signo del eje en el PK (0 en rectas).</summary>
        public double Radius;
        public string Code = "";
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

        /// <summary>
        /// Puntos de las parejas PK-desplazamiento, <b>ordenados por PK</b> (estable) como en el programa de referencia; el desplazamiento positivo va a la derecha del sentido del eje.
        /// Los PK fuera del eje (más de 0,5 mm) o no válidos se omiten con un aviso (el programa de referencia los omite sin avisar) [APP §57].
        /// </summary>
        public static List<StakePoint> PointsAt(PlanAxis axis, IEnumerable<StakePkOffset> pairs, List<string> warnings)
        {
            var list = new List<StakePoint>();
            foreach (var p in pairs)
            {
                var pt = Make(axis, p.Pk, p.Offset, false, warnings);
                if (pt != null) list.Add(pt);
            }
            var sorted = new List<StakePoint>(list.Count);
            foreach (var g in Ordered(list)) sorted.Add(g);
            return sorted;
        }

        /// <summary>Un punto por cada PK y cada desplazamiento (en ese orden), con la marca de singular de cada PK; sin reordenar.</summary>
        public static List<StakePoint> PointsAtOffsets(PlanAxis axis, IEnumerable<StakePk> pks, IList<double> offsets)
        {
            var list = new List<StakePoint>();
            foreach (var k in pks)
                foreach (double o in offsets)
                {
                    var pt = Make(axis, k.Pk, o, k.Singular, null);
                    if (pt != null) list.Add(pt);
                }
            return list;
        }

        /// <summary>
        /// PK y desplazamiento (positivo a la derecha) de cada punto respecto al eje, <b>ordenados por PK</b>; conservan el nombre, la cota y el código del punto.
        /// Un punto que no proyecta sobre el eje (más allá de un extremo, más de 0,5 mm) o no válido se omite con un aviso [APP §57, REF cap. 16 p. 505].
        /// </summary>
        public static List<StakePoint> ProjectPoints(PlanAxis axis, IEnumerable<PointRecord> points, List<string> warnings)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            var list = new List<StakePoint>();
            foreach (var p in points)
            {
                string name = string.IsNullOrEmpty(p.Name) ? "(sin nombre)" : p.Name;
                if (double.IsNaN(p.X) || double.IsNaN(p.Y) || double.IsInfinity(p.X) || double.IsInfinity(p.Y))
                {
                    if (warnings != null) warnings.Add("El punto «" + name + "» no tiene coordenadas válidas: se omite.");
                    continue;
                }
                var a = AxisQuery.Project(axis, p.X, p.Y);
                if (Math.Abs(a.Excess) > Tol)
                {
                    if (warnings != null) warnings.Add("El punto «" + name + "» no se proyecta sobre el eje (queda a " + Math.Abs(a.Excess).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " m de un extremo): se omite.");
                    continue;
                }
                list.Add(new StakePoint
                {
                    Name = p.Name ?? "", Pk = a.Pk, Offset = a.Offset, X = p.X, Y = p.Y, Z = p.Z,
                    AxisAzimuth = a.Azimuth, Azimuth = Staking.Normalize(a.Azimuth + (a.Offset < 0 ? 100 : a.Offset > 0 ? -100 : 0)), Radius = a.Radius,
                    Code = p.Code ?? ""
                });
            }
            return new List<StakePoint>(Ordered(list));
        }

        static StakePoint Make(PlanAxis axis, double pk, double offset, bool singular, List<string> warnings)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (double.IsNaN(pk) || double.IsInfinity(pk) || double.IsNaN(offset) || double.IsInfinity(offset))
            {
                if (warnings != null) warnings.Add("PK o desplazamiento no válido: se omite.");
                return null;
            }
            if (pk < axis.StartPk - Tol || pk > axis.EndPk + Tol)
            {
                if (warnings != null) warnings.Add("El P.K. " + pk.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " queda fuera del eje (" + axis.StartPk.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " a " + axis.EndPk.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + "): se omite.");
                return null;
            }
            var a = AxisQuery.PointAt(axis, pk);
            double r = a.Azimuth * Math.PI / 200.0;
            return new StakePoint
            {
                Pk = pk, Offset = offset,
                X = a.X + offset * Math.Cos(r), Y = a.Y - offset * Math.Sin(r),
                AxisAzimuth = a.Azimuth, Azimuth = Staking.Normalize(a.Azimuth + (offset < 0 ? 100 : offset > 0 ? -100 : 0)), Radius = a.Radius,
                Code = StakeCode.Format(pk, offset), Singular = singular
            };
        }

        static IEnumerable<StakePoint> Ordered(List<StakePoint> l)
        {
            var idx = new int[l.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            Array.Sort(idx, (a, b) => { int c = l[a].Pk.CompareTo(l[b].Pk); return c != 0 ? c : a.CompareTo(b); });
            foreach (int i in idx) yield return l[i];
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
