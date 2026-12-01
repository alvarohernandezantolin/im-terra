using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Las curvas de una cota concreta (spec 049, «cotas especiales»), con el mismo motor que «Curvar».</summary>
    public static class SpecialContour
    {
        const double Eps = 1e-9;

        /// <summary>La cota está entre la mínima y la máxima de la superficie.</summary>
        public static bool InRange(ISurface surface, double level) { return level >= surface.MinZ - Eps && level <= surface.MaxZ + Eps; }

        /// <summary>Curvas de nivel de la superficie a esa cota; en las cerradas no se repite el primer vértice.</summary>
        public static List<CurveLine> Lines(ISurface surface, double level)
        {
            var res = new List<CurveLine>();
            foreach (var line in surface.Contour(level))
            {
                bool closed = line.Count > 3 && Math.Abs(line[0].X - line[line.Count - 1].X) < Eps && Math.Abs(line[0].Y - line[line.Count - 1].Y) < Eps;
                if (closed) line.RemoveAt(line.Count - 1);
                res.Add(new CurveLine(line, closed));
            }
            return res;
        }
    }
}
