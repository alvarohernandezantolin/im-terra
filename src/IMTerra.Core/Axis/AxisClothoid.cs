using System;

namespace IMTerra.Core
{
    /// <summary>Adaptar a clotoide y adaptar a recta (spec 006b, RF-3 a RF-5). Devuelven un eje nuevo.</summary>
    public static class AxisClothoid
    {
        /// <summary>Encaja clotoide de entrada (parámetro a1) + arco de radio <paramref name="radius"/> + clotoide de salida (a2) en el vértice
        /// que une el elemento <paramref name="line"/> (recta) con el siguiente (recta).</summary>
        /// <exception cref="ArgumentException">No puede adaptarse a clotoide (ángulo del arco negativo o tangente mayor que la recta disponible).</exception>
        public static PlanAxis Insert(PlanAxis axis, int line, double radius, double a1, double a2) { throw new NotImplementedException(); }

        /// <summary>Sustituye el arco (o el grupo clotoide–arco–clotoide) que contiene el elemento <paramref name="element"/> por las dos rectas que se cortan en su vértice.</summary>
        public static PlanAxis ToLine(PlanAxis axis, int element) { throw new NotImplementedException(); }
    }
}
