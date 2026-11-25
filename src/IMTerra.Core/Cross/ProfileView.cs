using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Color RGB sin depender de ninguna biblioteca de dibujo (el núcleo no referencia System.Drawing).</summary>
    public struct Rgb
    {
        public readonly byte R, G, B;
        public Rgb(byte r, byte g, byte b) { R = r; G = g; B = b; }
        public override string ToString() { return R + "," + G + "," + B; }
        public override bool Equals(object obj) { return obj is Rgb && ((Rgb)obj).R == R && ((Rgb)obj).G == G && ((Rgb)obj).B == B; }
        public override int GetHashCode() { return (R << 16) | (G << 8) | B; }
    }

    /// <summary>Un corte vecino que el visor pinta junto al actual: su índice, cuántos pasos hay (−3 a 3, sin 0) y su color.</summary>
    public sealed class NeighborProfile
    {
        public int Index, Step;
        public Rgb Color;
    }

    /// <summary>
    /// Visor del editor de perfiles sin dibujar (spec 037b, RF-13): ventana mundo↔pantalla (distancia y cota ↔ píxeles, con el eje de cotas hacia arriba), factor
    /// vertical, zoom (más, menos, sobre un punto, ventana, extensión) y desplazamiento, pasos de rejilla y marcas, y los colores de los cortes vecinos.
    /// </summary>
    public sealed class ProfileView
    {
        /// <summary>Color del corte actual y de los previsualizados: 1, 2 y 3 atrás en rojo, amarillo y verde; 1, 2 y 3 adelante en azul, magenta y blanco [REF §3.33].</summary>
        public static readonly Rgb CurrentColor = new Rgb(0, 255, 255);
        static readonly Rgb[] BackColors = { new Rgb(255, 0, 0), new Rgb(255, 255, 0), new Rgb(0, 255, 0) };
        static readonly Rgb[] ForwardColors = { new Rgb(70, 110, 255), new Rgb(255, 0, 255), new Rgb(255, 255, 255) };
        /// <summary>Máximo de cortes previsualizados por lado.</summary>
        public const int MaxNeighbors = 3;

        public int Width { get; private set; }
        public int Height { get; private set; }
        /// <summary>Distancia y cota del centro de la ventana.</summary>
        public double CenterX { get; set; }
        public double CenterZ { get; set; }
        /// <summary>Píxeles por metro en horizontal.</summary>
        public double Scale { get; set; }
        /// <summary>Exageración vertical (1 = misma escala que en horizontal).</summary>
        public double VerticalFactor { get; set; }

        public ProfileView(int width, int height)
        {
            Width = Math.Max(1, width); Height = Math.Max(1, height);
            Scale = 50; VerticalFactor = 1; CenterX = 0; CenterZ = 0;
        }

        public void Resize(int width, int height) { Width = Math.Max(1, width); Height = Math.Max(1, height); }

        double ScaleZ { get { return Scale * VerticalFactor; } }

        public void ToScreen(double offset, double elevation, out double px, out double py)
        {
            px = Width / 2.0 + (offset - CenterX) * Scale;
            py = Height / 2.0 - (elevation - CenterZ) * ScaleZ;
        }

        public void FromScreen(double px, double py, out double offset, out double elevation)
        {
            offset = CenterX + (px - Width / 2.0) / Scale;
            elevation = CenterZ - (py - Height / 2.0) / ScaleZ;
        }

        /// <summary>Distancias y cotas de los bordes de la ventana (mínimo y máximo).</summary>
        public void Bounds(out double x0, out double x1, out double z0, out double z1)
        {
            FromScreen(0, Height, out x0, out z0);
            FromScreen(Width, 0, out x1, out z1);
        }

        // ------------------------------------------------------------------ Zoom y desplazamiento

        /// <summary>Acerca (factor &gt; 1) o aleja (&lt; 1) alrededor del centro.</summary>
        public void Zoom(double factor)
        {
            if (!(factor > 0) || double.IsInfinity(factor)) return;
            Scale = Clamp(Scale * factor);
        }

        /// <summary>Zoom alrededor de un punto de la pantalla: el punto del perfil bajo el cursor no se mueve.</summary>
        public void ZoomAt(double px, double py, double factor)
        {
            if (!(factor > 0) || double.IsInfinity(factor)) return;
            double x, z; FromScreen(px, py, out x, out z);
            Scale = Clamp(Scale * factor);
            double x2, z2; FromScreen(px, py, out x2, out z2);
            CenterX += x - x2; CenterZ += z - z2;
        }

        public void Pan(double dxPixels, double dyPixels)
        {
            CenterX -= dxPixels / Scale;
            CenterZ += dyPixels / ScaleZ;
        }

        static double Clamp(double s) { return Math.Max(1e-4, Math.Min(1e7, s)); }

        /// <summary>Ajusta la ventana a un rectángulo de distancia y cota (zoom ventana).</summary>
        public void ZoomWindow(double x0, double z0, double x1, double z1)
        {
            double xa = Math.Min(x0, x1), xb = Math.Max(x0, x1), za = Math.Min(z0, z1), zb = Math.Max(z0, z1);
            double w = Math.Max(xb - xa, 1e-6), h = Math.Max(zb - za, 1e-6);
            CenterX = (xa + xb) / 2; CenterZ = (za + zb) / 2;
            Scale = Clamp(Math.Min(Width / w, Height / (h * VerticalFactor)));
        }

        /// <summary>Ajusta la ventana a los vértices dados con un margen (fracción de cada lado); sin vértices no cambia. Un solo vértice o una cota constante no dan valores no válidos.</summary>
        public void ZoomExtents(IEnumerable<TraPoint> points, double margin = 0.1)
        {
            if (points == null) return;
            var pts = points.ToList();
            if (pts.Count == 0) return;
            double xa = pts.Min(t => t.Offset), xb = pts.Max(t => t.Offset), za = pts.Min(t => t.Elevation), zb = pts.Max(t => t.Elevation);
            double w = xb - xa, h = zb - za;
            if (w < 1) { double c = (xa + xb) / 2; xa = c - 0.5; xb = c + 0.5; w = 1; }
            if (h < 0.5) { double c = (za + zb) / 2; za = c - 0.25; zb = c + 0.25; h = 0.5; }
            double mx = w * margin, mz = h * margin;
            ZoomWindow(xa - mx, za - mz, xb + mx, zb + mz);
        }

        // ------------------------------------------------------------------ Rejilla

        /// <summary>Paso «bonito» (1, 2 o 5 por una potencia de 10) cuya separación en pantalla es de al menos <paramref name="minPixels"/>.</summary>
        public static double NiceStep(double pixelsPerUnit, double minPixels = 40)
        {
            if (!(pixelsPerUnit > 0)) return 1;
            double raw = minPixels / pixelsPerUnit;
            double pow = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            foreach (double m in new[] { 1.0, 2, 5, 10 })
                if (m * pow * pixelsPerUnit >= minPixels - 1e-9) return m * pow;
            return 10 * pow;
        }

        /// <summary>Paso de la rejilla horizontal (distancias) o vertical (cotas).</summary>
        public double GridStep(bool horizontal, double minPixels = 40) { return NiceStep(horizontal ? Scale : ScaleZ, minPixels); }

        /// <summary>Múltiplos del paso dentro de [min, max].</summary>
        public static List<double> GridLines(double min, double max, double step)
        {
            var list = new List<double>();
            if (!(step > 0) || !(max >= min)) return list;
            long a = (long)Math.Ceiling(min / step - 1e-9), b = (long)Math.Floor(max / step + 1e-9);
            if (b - a > 10000) return list;
            for (long k = a; k <= b; k++) list.Add(Math.Round(k * step, 9));
            return list;
        }

        // ------------------------------------------------------------------ Cortes vecinos

        /// <summary>
        /// Cortes a previsualizar junto al actual: hasta <paramref name="back"/> anteriores y <paramref name="forward"/> posteriores (0 a 3, los que existan), cada
        /// uno con su color [REF §3.33].
        /// </summary>
        public static List<NeighborProfile> Neighbors(int count, int index, int back, int forward)
        {
            var list = new List<NeighborProfile>();
            back = Math.Max(0, Math.Min(MaxNeighbors, back)); forward = Math.Max(0, Math.Min(MaxNeighbors, forward));
            for (int k = 1; k <= back; k++)
                if (index - k >= 0 && index - k < count) list.Add(new NeighborProfile { Index = index - k, Step = -k, Color = BackColors[k - 1] });
            for (int k = 1; k <= forward; k++)
                if (index + k >= 0 && index + k < count) list.Add(new NeighborProfile { Index = index + k, Step = k, Color = ForwardColors[k - 1] });
            return list;
        }
    }
}
