using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Suma de control de los vértices dibujados de una rasante (spec 006c, RF-11): detecta que la polilínea guardada se ha deformado respecto de sus datos.</summary>
    public static class GradeChecksum
    {
        /// <summary>FNV-1a de 64 bits sobre X e Y (redondeadas a 1e-6) de cada vértice de la polilínea, en hexadecimal.</summary>
        public static string Compute(IList<double> x, IList<double> y)
        {
            return AxisChecksum.Compute(x, y, null);
        }

        /// <summary>Suma de control de los vértices de una rasante tal como se dibujan (PK, cota) con el marco del perfil.</summary>
        public static string Compute(GradeLine line, ProfileFrame frame)
        {
            var xs = new List<double>(); var ys = new List<double>();
            foreach (var v in line.Vertices)
            {
                double x, y;
                frame.ToDrawing(v.Pk, v.Elevation, out x, out y);
                xs.Add(x); ys.Add(y);
            }
            return Compute(xs, ys);
        }
    }
}
