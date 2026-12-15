using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Transversal exacto de un terreno (aristas de la superficie incluidas) en un punto del eje (spec 007, RF-7).</summary>
    public static class SectionTerrain
    {
        /// <summary>
        /// Puntos (desplazamiento, cota) del terreno sobre la perpendicular al eje en (x, y) con azimut <paramref name="azimuthGon"/>, desde −half hasta +half
        /// (negativo a la izquierda). Los tramos fuera de la superficie se omiten.
        /// </summary>
        public static List<TraPoint> Transversal(ISurface surface, double x, double y, double azimuthGon, double half)
        {
            double a = azimuthGon * Math.PI / 200.0;
            double rx = Math.Cos(a), ry = -Math.Sin(a); // normal a la derecha
            var line = new Alignment(new[] { new XYZ(x - half * rx, y - half * ry, 0), new XYZ(x + half * rx, y + half * ry, 0) });
            var prof = line.Sample(surface, 1e9, true);
            var res = new List<TraPoint>();
            foreach (var p in prof)
            {
                if (double.IsNaN(p.Z)) continue;
                res.Add(new TraPoint { Offset = p.Dist - half, Elevation = p.Z, Layer = RefProgram.Code });
            }
            return res;
        }
    }
}
