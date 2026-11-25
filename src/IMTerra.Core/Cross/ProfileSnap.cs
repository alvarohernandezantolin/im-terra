using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    public enum SnapKind { None, Vertex, Midpoint }

    /// <summary>Resultado de buscar un imán: el punto (distancia y cota) y su origen; para un vértice, su índice (para un punto medio, el del vértice anterior).</summary>
    public sealed class SnapResult
    {
        public SnapKind Kind = SnapKind.None;
        public double Offset, Elevation;
        public int Index = -1;
    }

    /// <summary>Medida entre dos puntos del perfil: distancia, diferencias de distancia y de cota y pendiente (%).</summary>
    public sealed class ProfileMeasure
    {
        public double Distance, Dx, Dz, SlopePercent;
        /// <summary>True si los dos puntos están a la misma distancia (pendiente vertical, sin valor).</summary>
        public bool Vertical;

        public static ProfileMeasure Between(double x0, double z0, double x1, double z1)
        {
            double dx = x1 - x0, dz = z1 - z0;
            var m = new ProfileMeasure { Dx = dx, Dz = dz, Distance = Math.Sqrt(dx * dx + dz * dz) };
            if (Math.Abs(dx) < 1e-12) { m.Vertical = true; m.SlopePercent = double.NaN; }
            else m.SlopePercent = dz / dx * 100;
            return m;
        }

        /// <summary>Texto de la medida para la barra de estado: «Medir» (distancia y pendiente) o «Medir (XY)» (diferencias).</summary>
        public string Text(bool xy)
        {
            var inv = CultureInfo.InvariantCulture;
            if (xy) return "ΔX = " + Dx.ToString("0.000", inv) + "  ΔZ = " + Dz.ToString("0.000", inv);
            return "Distancia = " + Distance.ToString("0.000", inv) + "  Pendiente = " + (Vertical ? "vertical" : SlopePercent.ToString("0.00", inv) + " %");
        }
    }

    /// <summary>Imán del visor (spec 037b, RF-14): vértice o punto medio de una arista más cercano al cursor dentro de una tolerancia en píxeles.</summary>
    public static class ProfileSnap
    {
        /// <summary>
        /// Busca el punto de referencia más cercano a (<paramref name="px"/>, <paramref name="py"/>) en pantalla: los vértices y los puntos medios de las aristas,
        /// a no más de <paramref name="tolerancePixels"/>; a igual distancia gana el vértice.
        /// </summary>
        public static SnapResult Find(ProfileView view, IList<TraPoint> points, double px, double py, double tolerancePixels, bool vertices = true, bool midpoints = true)
        {
            var best = new SnapResult();
            if (view == null || points == null || !(tolerancePixels > 0)) return best;
            double bestD = tolerancePixels * tolerancePixels + 1e-12;
            if (vertices)
                for (int i = 0; i < points.Count; i++)
                {
                    double sx, sy; view.ToScreen(points[i].Offset, points[i].Elevation, out sx, out sy);
                    double d = (sx - px) * (sx - px) + (sy - py) * (sy - py);
                    if (d <= bestD) { bestD = d; best = new SnapResult { Kind = SnapKind.Vertex, Offset = points[i].Offset, Elevation = points[i].Elevation, Index = i }; }
                }
            if (midpoints)
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    double mx = (points[i].Offset + points[i + 1].Offset) / 2, mz = (points[i].Elevation + points[i + 1].Elevation) / 2;
                    double sx, sy; view.ToScreen(mx, mz, out sx, out sy);
                    double d = (sx - px) * (sx - px) + (sy - py) * (sy - py);
                    if (d < bestD - 1e-9) { bestD = d; best = new SnapResult { Kind = SnapKind.Midpoint, Offset = mx, Elevation = mz, Index = i }; }
                }
            return best;
        }
    }
}
