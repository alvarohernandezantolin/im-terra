using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Una flecha de pendiente: inserción del bloque <c>FLECHA</c> y su rótulo.</summary>
    public sealed class SlopeArrow
    {
        /// <summary>Punto de inserción del bloque (el origen de la flecha) y cota media del triángulo.</summary>
        public double X, Y, Z;
        /// <summary>Giro del bloque en radianes (ángulo matemático del descenso menos 90°, como el programa de referencia).</summary>
        public double Rotation;
        /// <summary>Escala del bloque (la flecha tiene tamaño unidad).</summary>
        public double Scale;
        /// <summary>Pendiente máxima del triángulo en %.</summary>
        public double SlopePercent;
        /// <summary>Texto con la pendiente (3 decimales por defecto).</summary>
        public string Text;
        /// <summary>Baricentro del triángulo (donde va el rótulo).</summary>
        public double TextX, TextY, TextZ;
        public int Triangle;
    }

    /// <summary>
    /// Flechas de pendiente (spec 023, RF-6): una por triángulo no vertical ni horizontal. El texto (pendiente máxima en %, 3 decimales) y el giro
    /// (ángulo matemático del descenso − 90°) son los de el programa de referencia ([APP] §27, error de giro &lt; 3·10⁻⁵ °). <b>La posición y la escala son de diseño propio</b>
    /// (D-G): la flecha se centra en el baricentro y mide <c>factor × la extensión del triángulo en la dirección del descenso</c>.
    /// </summary>
    public static class ArrowMap
    {
        public static List<SlopeArrow> Compute(TerrainTriangles t, double scaleFactor, int decimals = 3)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            var l = new List<SlopeArrow>();
            string fmt = "F" + Math.Max(0, decimals);
            for (int i = 0; i < t.Count; i++)
            {
                if (!t.Gradient(i, out double gx, out double gy)) continue;
                double s = 100 * Math.Sqrt(gx * gx + gy * gy);
                if (s == 0 || s > 1e9) continue;      // horizontal (sin sentido) o vertical (pendiente infinita)
                double az = AspectMap.DownhillAzimuthGon(t, i) * Math.PI / 200.0;   // desde el norte, horario
                double ux = Math.Sin(az), uy = Math.Cos(az);                         // descenso en planta
                // extensión del triángulo en la dirección del descenso
                double min = double.MaxValue, max = double.MinValue;
                for (int k = 0; k < 3; k++)
                {
                    double p = t.X[3 * i + k] * ux + t.Y[3 * i + k] * uy;
                    if (p < min) min = p;
                    if (p > max) max = p;
                }
                double len = (max - min) * scaleFactor;
                t.Centroid(i, out double cx, out double cy, out double cz);
                double rot = -az;                                                    // (90° − acimut) − 90°
                while (rot < 0) rot += 2 * Math.PI;
                l.Add(new SlopeArrow
                {
                    X = cx - ux * len / 2, Y = cy - uy * len / 2, Z = cz,
                    Rotation = rot, Scale = len, SlopePercent = s,
                    Text = s.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture),
                    TextX = cx, TextY = cy, TextZ = cz, Triangle = i
                });
            }
            return l;
        }
    }
}
