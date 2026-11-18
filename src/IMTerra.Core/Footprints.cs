using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Rectángulo orientado (centro, semiancho, semialto y giro en radianes).</summary>
    public struct OBox
    {
        public double Cx, Cy, Hw, Hh, Angle;

        public OBox(double cx, double cy, double hw, double hh, double angle)
        {
            Cx = cx; Cy = cy; Hw = hw; Hh = hh; Angle = angle;
        }

        /// <summary>Rectángulo orientado a partir de sus cuatro esquinas en orden.</summary>
        public static OBox FromCorners(double[] x, double[] y)
        {
            double cx = (x[0] + x[1] + x[2] + x[3]) / 4, cy = (y[0] + y[1] + y[2] + y[3]) / 4;
            double w = Math.Sqrt((x[1] - x[0]) * (x[1] - x[0]) + (y[1] - y[0]) * (y[1] - y[0]));
            double h = Math.Sqrt((x[2] - x[1]) * (x[2] - x[1]) + (y[2] - y[1]) * (y[2] - y[1]));
            return new OBox(cx, cy, w / 2, h / 2, Math.Atan2(y[1] - y[0], x[1] - x[0]));
        }

        /// <summary>Radio del círculo que lo contiene.</summary>
        public double Radius => Math.Sqrt(Hw * Hw + Hh * Hh);

        /// <summary>Solape por el teorema del eje separador (cuatro ejes: los lados de ambos rectángulos).</summary>
        public bool Intersects(OBox o)
        {
            double dx = o.Cx - Cx, dy = o.Cy - Cy;
            if (dx * dx + dy * dy > (Radius + o.Radius) * (Radius + o.Radius)) return false;
            foreach (double a in new[] { Angle, Angle + Math.PI / 2, o.Angle, o.Angle + Math.PI / 2 })
            {
                double ux = Math.Cos(a), uy = Math.Sin(a);
                double dist = Math.Abs(dx * ux + dy * uy);
                if (dist > Extent(ux, uy) + o.Extent(ux, uy)) return false;
            }
            return true;
        }

        /// <summary>Semiproyección del rectángulo sobre la dirección unitaria (ux, uy).</summary>
        double Extent(double ux, double uy)
        {
            double c = Math.Cos(Angle), s = Math.Sin(Angle);
            return Hw * Math.Abs(c * ux + s * uy) + Hh * Math.Abs(-s * ux + c * uy);
        }
    }

    /// <summary>Índice espacial de rectángulos (textos ya dibujados) para buscar solapes deprisa.</summary>
    public sealed class BoxIndex
    {
        readonly double _cell;
        readonly Dictionary<long, List<OBox>> _cells = new Dictionary<long, List<OBox>>();
        public int Count { get; private set; }

        public BoxIndex(double cell) { _cell = Math.Max(cell, 0.5); }

        long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

        public void Add(OBox b)
        {
            double r = b.Radius;
            int i0 = (int)Math.Floor((b.Cx - r) / _cell), i1 = (int)Math.Floor((b.Cx + r) / _cell);
            int j0 = (int)Math.Floor((b.Cy - r) / _cell), j1 = (int)Math.Floor((b.Cy + r) / _cell);
            // Textos enormes (títulos de plano): sólo se indexan si caben en un número razonable de celdas
            if ((long)(i1 - i0 + 1) * (j1 - j0 + 1) > 400) return;
            for (int i = i0; i <= i1; i++)
                for (int j = j0; j <= j1; j++)
                {
                    long k = Key(i, j);
                    if (!_cells.TryGetValue(k, out var l)) _cells[k] = l = new List<OBox>();
                    l.Add(b);
                }
            Count++;
        }

        public bool Hits(OBox b)
        {
            double r = b.Radius;
            int i0 = (int)Math.Floor((b.Cx - r) / _cell), i1 = (int)Math.Floor((b.Cx + r) / _cell);
            int j0 = (int)Math.Floor((b.Cy - r) / _cell), j1 = (int)Math.Floor((b.Cy + r) / _cell);
            for (int i = i0; i <= i1; i++)
                for (int j = j0; j <= j1; j++)
                    if (_cells.TryGetValue(Key(i, j), out var l))
                        foreach (var o in l) if (o.Intersects(b)) return true;
            return false;
        }

        public bool Hits(IEnumerable<OBox> boxes)
        {
            foreach (var b in boxes) if (Hits(b)) return true;
            return false;
        }
    }

    /// <summary>
    /// Colocación de cotas sin valores "redondos" (928.00: para eso están las curvas de nivel) y sin pisar
    /// otros textos. Prueba la posición propuesta y, si no vale, posiciones al azar en un radio pequeño.
    /// </summary>
    public sealed class SpotLayout
    {
        public double TextHeight = 1.2, OffsetX = 0.6, OffsetY = 0.3, AngleRad, MarkerSize = 0.6;
        /// <summary>Ancho medio de un carácter en múltiplos de la altura (depende del estilo de texto).</summary>
        public double CharWidth = 0.62;
        /// <summary>Margen alrededor del texto (máscara), en múltiplos de la altura.</summary>
        public double MaskGap = 0;
        public int Decimals = 2;
        /// <summary>Evitar cotas cuyo texto sale exacto (todos los decimales a cero).</summary>
        public bool AvoidExact = true;
        /// <summary>No colocar cotas cuyo texto o marcador pise otro texto.</summary>
        public bool AvoidOverlap = true;
        /// <summary>Radio máximo (m) en que se puede mover la cota.</summary>
        public double SearchRadius = 2;
        public int Tries = 40;
        public BoxIndex Obstacles = new BoxIndex(10);
        public Random Random = new Random(20251024);

        public int Moved, Skipped, ExactKept;

        /// <summary>Texto de la cota y del marcador como rectángulos (con un pequeño margen).</summary>
        public OBox[] Footprint(double x, double y, double z)
        {
            double h = TextHeight, a = AngleRad, c = Math.Cos(a), s = Math.Sin(a);
            int chars = GeomUtil.Fmt(z, Decimals, false).Length;
            double w = chars * CharWidth * h, pad = Math.Max(0.15, MaskGap) * h;
            // Inserción abajo a la izquierda, desplazada (ox, oy) en el sistema girado del texto
            double ox = OffsetX * h + w / 2, oy = OffsetY * h + h / 2;
            var text = new OBox(x + ox * c - oy * s, y + ox * s + oy * c, w / 2 + pad, h / 2 + pad, a);
            double m = Math.Max(MarkerSize / 2, 0.1 * h);
            return new[] { text, new OBox(x, y, m, m, 0) };
        }

        public bool IsExact(double z)
        {
            if (Decimals <= 0) return false; // sin decimales todas las cotas son enteras
            double shown = Math.Round(z, Math.Min(Decimals, 6), MidpointRounding.AwayFromZero);
            return Math.Abs(shown - Math.Round(shown)) < 1e-9;
        }

        /// <summary>
        /// Busca una posición para la cota cerca de (x, y). <paramref name="allowed"/> puede rechazar posiciones
        /// (fuera de la zona, demasiado cerca de otra cota...). Devuelve false si no hay ninguna sin solapes.
        /// Al aceptar, la huella se añade a los obstáculos.
        /// </summary>
        public bool TryPlace(ISurface s, ref double x, ref double y, out double z, Func<double, double, bool> allowed = null)
        {
            z = double.NaN;
            double fx = double.NaN, fy = double.NaN, fz = double.NaN; // primera posición sin solape, aunque sea exacta
            for (int t = 0; t <= Tries; t++)
            {
                double cx = x, cy = y;
                if (t > 0)
                {
                    if (SearchRadius <= 0) break;
                    // Al azar en el círculo, de más cerca a más lejos según avanzan los intentos
                    double r = SearchRadius * Math.Sqrt((t + Random.NextDouble()) / (Tries + 1));
                    double ang = Random.NextDouble() * 2 * Math.PI;
                    cx = x + r * Math.Cos(ang); cy = y + r * Math.Sin(ang);
                }
                if (!s.TryGetZ(cx, cy, out double cz)) continue;
                if (allowed != null && !allowed(cx, cy)) continue;
                var fp = Footprint(cx, cy, cz);
                if (AvoidOverlap && Obstacles.Hits(fp)) continue;
                if (AvoidExact && IsExact(cz))
                {
                    if (double.IsNaN(fx)) { fx = cx; fy = cy; fz = cz; }
                    continue;
                }
                Accept(ref x, ref y, out z, cx, cy, cz, t > 0);
                return true;
            }
            if (!double.IsNaN(fx))
            {
                // Terreno a cota exacta en todo el entorno (p. ej. una plataforma proyectada): se deja
                ExactKept++;
                Accept(ref x, ref y, out z, fx, fy, fz, fx != x || fy != y);
                return true;
            }
            Skipped++;
            return false;
        }

        void Accept(ref double x, ref double y, out double z, double cx, double cy, double cz, bool moved)
        {
            if (moved) Moved++;
            x = cx; y = cy; z = cz;
            if (AvoidOverlap) foreach (var b in Footprint(cx, cy, cz)) Obstacles.Add(b);
        }
    }
}
