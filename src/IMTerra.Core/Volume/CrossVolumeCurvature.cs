using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Corrección por curvatura de Pappus (spec 036, RF-7): el volumen que barre un área alrededor de un eje curvo se multiplica por <c>1 − e/R</c>, con e la distancia al eje del
    /// centroide del área (positiva a la derecha) y R el radio con signo del eje (positivo si gira a la derecha: el centro queda a la derecha, y un área a ese lado recorre menos).
    /// <b>Es una aproximación:</b> en recta coincide con el programa de referencia (sin corrección) pero en curva no reproduce su resultado [APP §47].
    /// </summary>
    public static class CrossVolumeCurvature
    {
        /// <summary>Factor de Pappus para un centroide a la distancia <paramref name="e"/> y un radio con signo <paramref name="r"/> (0 = recta).</summary>
        public static double Factor(double e, double r)
        {
            if (Math.Abs(r) < 1e-9 || Math.Abs(r) > 1e6) return 1;   // recta (R = 0 o un radio enorme, como el de un extremo de clotoide)
            return Math.Max(0, 1 - e / r);
        }

        /// <summary>Corrige las áreas de una fila con el radio del eje en su P.K.</summary>
        public static void Apply(PlanAxis axis, CrossVolumeRow row)
        {
            var p = AxisQuery.PointAt(axis, row.Pk);
            row.Radius = p.Radius;
            row.CorrCut = row.SupCut * Factor(row.CutCentroid, p.Radius);
            row.CorrFill = row.SupFill * Factor(row.FillCentroid, p.Radius);
        }
    }
}
