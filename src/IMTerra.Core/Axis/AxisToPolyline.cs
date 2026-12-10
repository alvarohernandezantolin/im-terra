using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Vértice de la polilínea de un eje: punto y bulge (tangente de un cuarto del ángulo del tramo que empieza en él; positivo a izquierdas).</summary>
    public sealed class AxisPolyVertex
    {
        public double X, Y, Bulge;
    }

    /// <summary>
    /// Convertir Eje a Polilínea (spec 062, RF-4; §78.3 de Funciones_probadas.md): las rectas son un vértice, los arcos un tramo con bulge y las
    /// clotoides se discretizan en vértices cada <c>interval</c> de longitud de arco desde su comienzo, más uno en el final.
    /// </summary>
    public static class AxisToPolyline
    {
        public static List<AxisPolyVertex> Build(PlanAxis axis, double interval)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            if (double.IsNaN(interval) || double.IsInfinity(interval) || interval <= 0) throw new ArgumentException("intervalo de discretización no válido");
            var res = new List<AxisPolyVertex>();
            foreach (var e in axis.Elements)
            {
                if (e.Kind == AxisKind.Clothoid)
                {
                    int n = (int)Math.Floor(e.Length / interval + 1e-9);
                    for (int k = 0; k <= n; k++)
                    {
                        double s = k * interval;
                        if (k > 0 && e.Length - s < 1e-9) break; // el final se añade con el elemento siguiente
                        double x, y, az; e.PointAt(Math.Min(s, e.Length), out x, out y, out az);
                        res.Add(new AxisPolyVertex { X = x, Y = y });
                    }
                }
                else
                {
                    double bulge = 0;
                    if (e.Kind == AxisKind.Arc && e.Radius != 0) bulge = -Math.Sign(e.Radius) * Math.Tan(e.Length / Math.Abs(e.Radius) / 4.0);
                    res.Add(new AxisPolyVertex { X = e.X, Y = e.Y, Bulge = bulge });
                }
            }
            double ex, ey; axis.EndPoint(out ex, out ey);
            res.Add(new AxisPolyVertex { X = ex, Y = ey });
            return res;
        }
    }
}
