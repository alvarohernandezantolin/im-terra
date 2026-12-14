using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Opciones de los peines de <see cref="SlopeCombs.Build"/> (cuadro «Peines» de el programa de referencia, §68).</summary>
    public sealed class CombOptions
    {
        /// <summary>Trazos cortos entre dos largos.</summary>
        public int ShortCount = 3;
        /// <summary>Separación entre trazos a lo largo de la polilínea.</summary>
        public double Spacing = 1;
        /// <summary>Longitud corta y larga: solo importa su relación (1/3 por defecto): el largo llega al contacto y el corto mide esa fracción.</summary>
        public double ShortLength = 1, LongLength = 3;
    }

    /// <summary>Un trazo de peine: del punto de la polilínea hacia el contacto.</summary>
    public sealed class SlopeComb
    {
        public double X1, Y1, Z1, X2, Y2, Z2;
        /// <summary>Verdadero en el lado ascendente (terreno por encima de la polilínea; color de desmonte).</summary>
        public bool Rising;
        public bool IsLong;
        /// <summary>Longitud del trazo y distancia entera hasta el contacto.</summary>
        public double Length, FullLength;
    }

    /// <summary>
    /// Peines de los taludes (spec 052, RF-4 [APP §68]): a lo largo de cada tramo y lado, cada «separación» sale un trazo por la normal hacia el
    /// contacto; el largo llega a él y los cortos (entre dos largos) miden <c>corta/larga</c> de la distancia. Con un talud desactivado no se
    /// dibuja nada de ese lado (D-3). La posición del primer trazo no se dedujo de el programa de referencia (D-6): empieza a media separación del inicio.
    /// </summary>
    public static class SlopeCombs
    {
        public static List<SlopeComb> Build(SlopeContactResult res, ContactOptions o, CombOptions c)
        {
            var list = new List<SlopeComb>();
            if (res == null || o == null || res.Chains.Count == 0) return list;
            var P = new List<XYZ>(o.Points);
            int np = P.Count;
            int segs = o.Closed ? np : np - 1;
            if (segs < 1) return list;
            double ratio = c.LongLength > 0 ? c.ShortLength / c.LongLength : 1.0 / 3;
            int period = Math.Max(0, c.ShortCount) + 1;
            double sp = Math.Max(1e-3, c.Spacing);

            var sides = new List<double>();   // +1 = izquierda del sentido de la polilínea, −1 = derecha
            if (o.Closed)
            {
                double area = 0;
                for (int i = 0; i < np; i++) { var a = P[i]; var b = P[(i + 1) % np]; area += a.X * b.Y - b.X * a.Y; }
                bool ccw = area > 0;
                sides.Add(o.Side == ContactSide.Inside ? (ccw ? 1 : -1) : (ccw ? -1 : 1));
            }
            else
            {
                if (o.Side != ContactSide.Right) sides.Add(1);
                if (o.Side != ContactSide.Left) sides.Add(-1);
            }

            foreach (double sgn in sides)
            {
                double cum = 0, next = sp / 2;
                int k = 0;
                for (int i = 0; i < segs; i++)
                {
                    var a = P[i]; var b = P[(i + 1) % np];
                    double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
                    if (len < 1e-12) continue;
                    double tx = dx / len, ty = dy / len, nx = -ty * sgn, ny = tx * sgn;
                    while (next <= cum + len + 1e-9)
                    {
                        double s = next - cum;
                        double qx = a.X + tx * s, qy = a.Y + ty * s, qz = a.Z + (b.Z - a.Z) * s / len;
                        double r, hz;
                        if (Hit(res, qx, qy, nx, ny, out r, out hz) && Math.Abs(hz - qz) > 1e-6)
                        {
                            bool rising = hz > qz;
                            if ((rising && o.UseCut) || (!rising && o.UseFill))
                            {
                                bool isLong = k % period == 0;
                                double l = isLong ? r : r * ratio;
                                list.Add(new SlopeComb
                                {
                                    X1 = qx, Y1 = qy, Z1 = qz, X2 = qx + nx * l, Y2 = qy + ny * l, Z2 = qz + (hz - qz) * (isLong ? 1 : ratio),
                                    Rising = rising, IsLong = isLong, Length = l, FullLength = r
                                });
                            }
                        }
                        k++;
                        next += sp;
                    }
                    cum += len;
                }
            }
            return list;
        }

        /// <summary>Primer corte del rayo (q, n) con las cadenas de contacto: distancia y cota del contacto.</summary>
        static bool Hit(SlopeContactResult res, double qx, double qy, double nx, double ny, out double dist, out double z)
        {
            dist = double.MaxValue; z = 0;
            foreach (var chain in res.Chains)
                for (int i = 0; i + 1 < chain.Count; i++)
                {
                    var a = chain[i]; var b = chain[i + 1];
                    double ex = b.X - a.X, ey = b.Y - a.Y;
                    double den = nx * ey - ny * ex;
                    if (Math.Abs(den) < 1e-14) continue;
                    double rx = a.X - qx, ry = a.Y - qy;
                    double r = (rx * ey - ry * ex) / den;      // distancia a lo largo del rayo
                    double u = (rx * ny - ry * nx) / den;      // posición en el tramo del contacto
                    if (r <= 1e-9 || u < -1e-9 || u > 1 + 1e-9) continue;
                    if (r < dist) { dist = r; z = a.Z + u * (b.Z - a.Z); }
                }
            return dist < double.MaxValue;
        }
    }
}
