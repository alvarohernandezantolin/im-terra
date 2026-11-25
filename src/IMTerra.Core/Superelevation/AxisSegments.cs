using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Tramo del eje para peraltes y sobreanchos: recta (<c>Radius</c> = 0) o curva (arcos y clotoides contiguos del mismo signo).</summary>
    public sealed class AxisSegment
    {
        public double Start, End, Radius;
        public double Length { get { return End - Start; } }
        public bool IsCurve { get { return Radius != 0; } }
    }

    public static class AxisSegments
    {
        /// <summary>
        /// Rectas y curvas del eje en orden. Los arcos y las clotoides contiguos del mismo signo forman una sola curva, con el radio del primer arco
        /// (el reparto del peralte con clotoides no está observado en el programa de referencia: se avisa).
        /// </summary>
        public static List<AxisSegment> Build(PlanAxis axis, IList<string> warnings)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            var res = new List<AxisSegment>();
            bool warnedClothoid = false;
            foreach (var e in axis.Elements)
            {
                if (e.Length <= 0) continue;
                if (e.Kind == AxisKind.Clothoid && !warnedClothoid)
                {
                    warnedClothoid = true;
                    if (warnings != null) warnings.Add("El eje tiene clotoides: el peralte y el sobreancho se calculan sobre la curva completa (clotoides y arco), un caso que no se ha observado en el programa de referencia.");
                }
                double r = e.Kind == AxisKind.Line ? 0 : e.Radius;
                var last = res.Count > 0 ? res[res.Count - 1] : null;
                if (last != null && Math.Abs(last.End - e.Pk) < 1e-6 && ((last.Radius == 0 && r == 0) || (last.Radius != 0 && r != 0 && Math.Sign(last.Radius) == Math.Sign(r) && e.Kind != AxisKind.Line)))
                {
                    last.End = e.EndPk;
                    if (last.Radius != 0 && e.Kind == AxisKind.Arc) last.Radius = e.Radius;
                    continue;
                }
                res.Add(new AxisSegment { Start = e.Pk, End = e.EndPk, Radius = r });
            }
            return res;
        }
    }
}
