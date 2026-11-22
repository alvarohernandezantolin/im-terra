using System;

namespace IMTerra.Core
{
    /// <summary>Lugares geométricos y tangencias de las alineaciones (spec 006d, RF-2 a RF-4).</summary>
    public static class AlignmentGeometry
    {
        /// <summary>Centro de la circunferencia de radio |radius| que pasa por P1 y P2, a la izquierda (radio negativo) o a la derecha (positivo) del sentido P1→P2.</summary>
        public static void CircleThrough(double x1, double y1, double x2, double y2, double radius, out double cx, out double cy) { throw new NotImplementedException(); }
    }
}
