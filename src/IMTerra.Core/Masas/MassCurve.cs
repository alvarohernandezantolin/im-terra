using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Curvas del diagrama «de volumen por tramos» de el programa de referencia (spec 044, RF-3): una polilínea cerrada de desmonte y otra de terraplén (en negativo).</summary>
    public sealed class MassCurves
    {
        public List<double[]> Cut = new List<double[]>(), Fill = new List<double[]>();
        /// <summary>Extremos de los ejes de volumen: mayor desmonte (positivo) y mayor terraplén (negativo).</summary>
        public double MaxCut, MinFill;
        /// <summary>Desfase de las abscisas respecto al P.K. del perfil (el intervalo del muestreo) [APP §60].</summary>
        public double Shift;
    }

    public static class MassCurve
    {
        /// <summary>
        /// Vértices como los de el programa de referencia [APP §60]: empieza en (x0, −0,001) y (x0, 0); cada tramo aporta (P.K. − desfase, volumen) con el desfase igual al
        /// intervalo del primer tramo; el último tramo se cierra en 0 (0,001 en el terraplén) y se añade el vértice de cierre (x + 0,01, 0,001).
        /// </summary>
        public static MassCurves Build(IList<MassStretch> stretches)
        {
            var c = new MassCurves();
            if (stretches == null || stretches.Count == 0) return c;
            double shift = stretches[0].Pk - stretches[0].PkStart;
            c.Shift = shift;
            double x0 = stretches[0].Pk - shift;
            c.Cut.Add(new[] { x0, -0.001 }); c.Fill.Add(new[] { x0, -0.001 });
            for (int i = 0; i < stretches.Count; i++)
            {
                var s = stretches[i];
                double x = s.Pk - shift;
                bool last = i == stretches.Count - 1;
                c.Cut.Add(new[] { x, last ? 0.0 : s.Cut });
                c.Fill.Add(new[] { x, last ? 0.001 : -s.Fill });
                if (!last) { c.MaxCut = Math.Max(c.MaxCut, s.Cut); c.MinFill = Math.Min(c.MinFill, -s.Fill); }
            }
            double xl = stretches[stretches.Count - 1].Pk - shift;
            c.Cut.Add(new[] { xl + 0.01, 0.001 }); c.Fill.Add(new[] { xl + 0.01, 0.001 });
            return c;
        }
    }
}
