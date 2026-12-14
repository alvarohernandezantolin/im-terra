using System;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>
    /// <i>Adaptar a Curva</i> y <i>Editar Vértice…</i> de <i>Ejes ▸ Editar eje</i> (spec 060, RF-6). Sin oráculo de el programa de referencia (§76.8): se siguen el manual y
    /// los mensajes de <c>ejes.msg</c>. Devuelven un eje nuevo; las alineaciones tipadas se descartan con aviso, como en las demás ediciones.
    /// </summary>
    public static class AxisVertexEdit
    {
        /// <summary>
        /// Curva circular de radio <paramref name="radius"/> en el vértice que une la recta <paramref name="line"/> con la siguiente
        /// («Insertada curva de radio %0.3lf»).
        /// </summary>
        /// <exception cref="ArgumentException">«ERROR: No puede adaptarse a curva»: el vértice no une dos rectas, el radio no es positivo o la tangente no cabe.</exception>
        public static PlanAxis AdaptToCurve(PlanAxis axis, int line, double radius)
        {
            try { return AxisClothoid.Insert(axis, line, radius, 0, 0); }
            catch (ArgumentException e)
            {
                throw new ArgumentException("ERROR: No puede adaptarse a curva" + e.Message.Replace("No puede adaptarse a clotoide", ""));
            }
        }

        /// <summary>
        /// Cambia la curva (con sus clotoides, si las tiene) que contiene el elemento <paramref name="element"/>: la sustituye por las dos rectas que
        /// se cortan en su vértice y encaja la nueva con radio <paramref name="radius"/> y los parámetros de entrada y salida (0 = sin clotoide).
        /// Con radio 0 solo queda el vértice (<i>Adaptar a Recta</i>).
        /// </summary>
        /// <exception cref="ArgumentException">El elemento es una recta o la curva no está entre dos rectas, o la nueva no cabe.</exception>
        public static PlanAxis Edit(PlanAxis axis, int element, double radius, double a1, double a2)
        {
            if (axis == null || element < 0 || element >= axis.Elements.Count) throw new ArgumentException("el elemento no existe");
            if (axis.Elements[element].Kind == AxisKind.Line) throw new ArgumentException("el elemento es una recta: no hay vértice de curva que editar");
            int first = element;
            while (first > 0 && axis.Elements[first - 1].Kind == AxisKind.Clothoid) first--;
            if (first == 0 || axis.Elements[first - 1].Kind != AxisKind.Line) throw new ArgumentException("la curva no está entre dos rectas");
            int line = first - 1;
            var straight = AxisClothoid.ToLine(axis, element);
            if (radius == 0) return straight;
            if (a1 > 0 && a2 > 0) return AxisClothoid.Insert(straight, line, radius, a1, a2);
            if (a1 == 0 && a2 == 0) return AdaptToCurve(straight, line, radius);
            return AxisClothoid.Insert(straight, line, radius, a1, a2);
        }

        public static string Inserted(double radius) { return "Insertada curva de radio " + radius.ToString("0.000", CultureInfo.InvariantCulture); }
    }
}
