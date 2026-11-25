using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Paletas propias de IM-Terra (spec 023, RF-1/RF-2): colores base para la paleta automática y paletas por defecto de pendientes y orientaciones.
    /// No se copian las paletas de el programa de referencia (son datos de su instalación); sus ficheros <c>.plm</c> se pueden cargar con <see cref="PaletteIO"/>.
    /// </summary>
    public static class DefaultPalettes
    {
        public static readonly string[] Names = { "Espectro", "Frío a calor", "Gris", "Relieve" };

        /// <summary>Colores base (20) de una paleta automática por nombre; un nombre desconocido da «Espectro».</summary>
        public static List<int> Base(string name)
        {
            var l = new List<int>();
            const int n = 20;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)(n - 1);
                switch ((name ?? "").Trim().ToLowerInvariant())
                {
                    case "gris": { int v = (int)Math.Round(t * 255); l.Add(Palette.Rgb(v, v, v)); break; }
                    case "frío a calor": l.Add(Lerp(Palette.Rgb(40, 90, 220), Palette.Rgb(255, 255, 255), Palette.Rgb(220, 50, 40), t)); break;
                    case "relieve": l.Add(Lerp(Palette.Rgb(70, 130, 90), Palette.Rgb(235, 220, 140), Palette.Rgb(150, 100, 70), t)); break;
                    default: l.Add(Hsv(280 * (1 - t), 1, 1)); break;      // espectro: del violeta al rojo
                }
            }
            return l;
        }

        /// <summary>Pendientes en %: cinco intervalos (&lt; 2, 2-5, 5-10, 10-15, 15-100) o, con <paramref name="negative"/>, sus equivalentes negativos (−10000 a 0).</summary>
        public static Palette Slope(bool negative)
        {
            int[] c = { Palette.Rgb(140, 102, 255), Palette.Rgb(255, 236, 102), Palette.Rgb(102, 255, 102), Palette.Rgb(166, 211, 255), Palette.Rgb(225, 192, 255) };
            var p = new Palette();
            if (!negative)
            {
                double[] lim = { 0, 2, 5, 10, 15, 100 };
                string[] lab = { "< 2 %", "2 - 5 %", "5 - 10 %", "10 - 15 %", "15 - 100" };
                for (int i = 0; i < 5; i++) p.Add(lim[i], lim[i + 1], c[i], lab[i]);
            }
            else
            {
                double[] lim = { -10000, -15, -10, -5, -2, 0 };
                string[] lab = { "-10000 - -15", "-15 - -10", "-10 - -5", "-5 - -2", "-2 - 0" };
                for (int i = 0; i < 5; i++) p.Add(lim[i], lim[i + 1], c[4 - i], lab[i]);
            }
            return p;
        }

        /// <summary>Ocho sectores de 50 gon (N, NE, E, SE, S, SW, W, NW); el norte se parte en dos intervalos (375-400 y 0-25).</summary>
        public static Palette Aspect()
        {
            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW", "N" };
            double[] lim = { 0, 25, 75, 125, 175, 225, 275, 325, 375, 400 };
            int[] c = { Palette.Rgb(198, 0, 152), Palette.Rgb(214, 0, 33), Palette.Rgb(0, 107, 230), Palette.Rgb(0, 239, 222), Palette.Rgb(0, 255, 66), Palette.Rgb(76, 253, 1), Palette.Rgb(255, 247, 0), Palette.Rgb(255, 156, 0), Palette.Rgb(198, 0, 152) };
            var p = new Palette();
            for (int i = 0; i < 9; i++) p.Add(lim[i], lim[i + 1], c[i], names[i]);
            return p;
        }

        static int Lerp(int a, int b, int c, double t)
        {
            return t < 0.5 ? Mix(a, b, t * 2) : Mix(b, c, (t - 0.5) * 2);
        }

        static int Mix(int a, int b, double t)
        {
            Palette.Split(a, out int r1, out int g1, out int b1); Palette.Split(b, out int r2, out int g2, out int b2);
            return Palette.Rgb((int)Math.Round(r1 + (r2 - r1) * t), (int)Math.Round(g1 + (g2 - g1) * t), (int)Math.Round(b1 + (b2 - b1) * t));
        }

        static int Hsv(double h, double s, double v)
        {
            h = ((h % 360) + 360) % 360; double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c;
            double r, g, b;
            if (h < 60) { r = c; g = x; b = 0; } else if (h < 120) { r = x; g = c; b = 0; } else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; } else if (h < 300) { r = x; g = 0; b = c; } else { r = c; g = 0; b = x; }
            return Palette.Rgb((int)Math.Round((r + m) * 255), (int)Math.Round((g + m) * 255), (int)Math.Round((b + m) * 255));
        }
    }
}
