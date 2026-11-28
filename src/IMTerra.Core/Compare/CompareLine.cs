using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Línea de corte de un perfil rápido (spec 042, RF-3): una polilínea cualquiera o dos puntos pasan a ser un eje auxiliar con PK desde el dado (0 por defecto),
    /// sin guardar ningún <c>.EJE</c>. Los vértices repetidos se quitan.
    /// </summary>
    public static class CompareLine
    {
        public static PlanAxis FromPoints(double x1, double y1, double x2, double y2, double startPk = 0, string name = "Corte")
        {
            return FromVertices(new[] { x1, x2 }, new[] { y1, y2 }, null, startPk, name);
        }

        /// <summary>Eje auxiliar de rectas y arcos (<paramref name="bulge"/> de cada tramo como en una polilínea; puede ser null).</summary>
        public static PlanAxis FromVertices(IList<double> x, IList<double> y, IList<double> bulge, double startPk = 0, string name = "Corte")
        {
            if (x == null || y == null || x.Count != y.Count) throw new ArgumentException("Los vértices de la línea no cuadran.");
            var xs = new List<double>(); var ys = new List<double>(); var bs = new List<double>();
            for (int i = 0; i < x.Count; i++)
            {
                if (double.IsNaN(x[i]) || double.IsNaN(y[i]) || double.IsInfinity(x[i]) || double.IsInfinity(y[i])) throw new ArgumentException("Un vértice de la línea no es válido.");
                if (xs.Count > 0 && Math.Abs(x[i] - xs[xs.Count - 1]) < 1e-9 && Math.Abs(y[i] - ys[ys.Count - 1]) < 1e-9) continue;
                xs.Add(x[i]); ys.Add(y[i]); bs.Add(bulge != null && i < bulge.Count ? bulge[i] : 0);
            }
            if (xs.Count < 2) throw new ArgumentException("La línea de corte necesita al menos dos puntos distintos.");
            var axis = AxisBuilder.FromVertices(xs, ys, bs, startPk, false);
            axis.Name = string.IsNullOrWhiteSpace(name) ? "Corte" : name.Trim();
            return axis;
        }
    }
}
