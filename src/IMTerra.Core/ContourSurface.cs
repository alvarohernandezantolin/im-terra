using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Superficie a partir de curvas de nivel, para cuando no hay modelo del terreno (curvas antiguas o de otras empresas).
    /// Sobre una curva la cota es la de la curva; entre dos curvas se interpola según la distancia a la más
    /// próxima de cada cota (lineal a lo largo de cualquier recta que las cruce). Los perfiles incluyen como
    /// cambios de pendiente todos los cruces con las curvas, como el perfil clásico «desde curvas».
    /// En cimas y fondos cerrados (sólo hay curvas de una cota alrededor) la cota es la de esa curva.
    /// </summary>
    public sealed class ContourSurface : ISurface
    {
        readonly List<XYZ[]> _curves;
        readonly double _cell, _maxGap;
        readonly Dictionary<long, List<long>> _grid = new Dictionary<long, List<long>>(); // (curva << 32) | tramo
        readonly Bounds2 _bounds;
        readonly double _minZ, _maxZ;

        public string Name { get; }
        public string SourcePath => null;
        public Bounds2 Bounds => _bounds;
        public double MinZ => _minZ;
        public double MaxZ => _maxZ;
        public int CurveCount => _curves.Count;

        /// <param name="maxGap">Distancia máxima a una curva para dar cota (m); más lejos no hay dato.</param>
        public ContourSurface(IEnumerable<IList<XYZ>> curves, string name = "Curvas de nivel", double maxGap = 150, double cell = 20)
        {
            Name = name;
            _cell = Math.Max(1, cell);
            _maxGap = maxGap;
            _curves = curves.Where(c => c != null && c.Count >= 2).Select(c => c.ToArray()).ToList();
            var bb = Bounds2.Empty; // Bounds2 es una estructura: se acumula en una variable local
            _minZ = double.MaxValue; _maxZ = double.MinValue;
            for (int ci = 0; ci < _curves.Count; ci++)
            {
                var c = _curves[ci];
                foreach (var p in c) { bb.Add(p.X, p.Y); _minZ = Math.Min(_minZ, p.Z); _maxZ = Math.Max(_maxZ, p.Z); }
                for (int k = 1; k < c.Length; k++)
                {
                    long code = ((long)ci << 32) | (uint)(k - 1);
                    foreach (long key in Cells(c[k - 1].X, c[k - 1].Y, c[k].X, c[k].Y))
                    {
                        if (!_grid.TryGetValue(key, out var l)) _grid[key] = l = new List<long>();
                        l.Add(code);
                    }
                }
            }
            _bounds = bb;
            if (_curves.Count == 0) { _minZ = _maxZ = 0; }
        }

        long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

        IEnumerable<long> Cells(double x0, double y0, double x1, double y1)
        {
            int i0 = (int)Math.Floor(Math.Min(x0, x1) / _cell), i1 = (int)Math.Floor(Math.Max(x0, x1) / _cell);
            int j0 = (int)Math.Floor(Math.Min(y0, y1) / _cell), j1 = (int)Math.Floor(Math.Max(y0, y1) / _cell);
            for (int i = i0; i <= i1; i++)
                for (int j = j0; j <= j1; j++)
                    yield return Key(i, j);
        }

        public bool TryGetZ(double x, double y, out double z)
        {
            z = double.NaN;
            // Distancia mínima a las curvas de cada cota, buscando por anillos de celdas hacia fuera
            var best = new Dictionary<long, double>(); // cota (cm) -> distancia
            var zOf = new Dictionary<long, double>();
            var seen = new HashSet<long>();
            int ci0 = (int)Math.Floor(x / _cell), cj0 = (int)Math.Floor(y / _cell);
            int maxRing = (int)Math.Ceiling(_maxGap / _cell) + 1;
            for (int ring = 0; ring <= maxRing; ring++)
            {
                for (int a = -ring; a <= ring; a++)
                    for (int b = -ring; b <= ring; b++)
                    {
                        if (Math.Max(Math.Abs(a), Math.Abs(b)) != ring) continue;
                        if (!_grid.TryGetValue(Key(ci0 + a, cj0 + b), out var l)) continue;
                        foreach (long code in l)
                        {
                            if (!seen.Add(code)) continue;
                            var c = _curves[(int)(code >> 32)];
                            int k = (int)(code & 0xffffffff);
                            var p = c[k]; var q = c[k + 1];
                            double dx = q.X - p.X, dy = q.Y - p.Y, l2 = dx * dx + dy * dy;
                            double t = l2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((x - p.X) * dx + (y - p.Y) * dy) / l2));
                            double px = p.X + t * dx, py = p.Y + t * dy, d = Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                            double zz = p.Z + t * (q.Z - p.Z);
                            long vk = (long)Math.Round(zz * 100);
                            if (!best.TryGetValue(vk, out double bd) || d < bd) { best[vk] = d; zOf[vk] = zz; }
                        }
                    }
                // Se para cuando ya hay dos cotas distintas más cerca que el anillo siguiente
                if (best.Count >= 2)
                {
                    var two = best.OrderBy(kv => kv.Value).Take(2).ToList();
                    if (two[1].Value <= ring * _cell) break;
                }
                else if (best.Count == 1 && best.First().Value <= ring * _cell && ring * _cell > _maxGap) break;
            }
            if (best.Count == 0) return false;
            var order = best.OrderBy(kv => kv.Value).ToList();
            var A = order[0];
            if (A.Value > _maxGap) return false;
            if (order.Count == 1 || A.Value < 1e-9) { z = zOf[A.Key]; return true; }
            var B = order[1];
            if (B.Value > _maxGap) { z = zOf[A.Key]; return true; } // cima o fondo: sólo una cota alrededor
            double za = zOf[A.Key], zb = zOf[B.Key];
            z = za + (zb - za) * A.Value / (A.Value + B.Value);
            return true;
        }

        /// <summary>Cruces del segmento con las curvas (son los cambios de pendiente de esta superficie).</summary>
        public void AddBreaks(double x1, double y1, double x2, double y2, List<double> ts)
        {
            var seen = new HashSet<long>();
            double rx = x2 - x1, ry = y2 - y1;
            foreach (long key in Cells(x1, y1, x2, y2))
            {
                if (!_grid.TryGetValue(key, out var l)) continue;
                foreach (long code in l)
                {
                    if (!seen.Add(code)) continue;
                    var c = _curves[(int)(code >> 32)];
                    int k = (int)(code & 0xffffffff);
                    var p = c[k]; var q = c[k + 1];
                    double sx = q.X - p.X, sy = q.Y - p.Y, den = rx * sy - ry * sx;
                    if (Math.Abs(den) < 1e-12) continue;
                    double qx = p.X - x1, qy = p.Y - y1;
                    double t = (qx * sy - qy * sx) / den, u = (qx * ry - qy * rx) / den;
                    if (t > 0 && t < 1 && u >= 0 && u <= 1) ts.Add(t);
                }
            }
        }

        public List<List<XYZ>> Contour(double level) =>
            _curves.Where(c => Math.Abs(c[0].Z - level) < 1e-6).Select(c => c.ToList()).ToList();

        public string Describe() => string.Format("Curvas de nivel: {0} curvas, Z[{1:F2} .. {2:F2}]", _curves.Count, _minZ, _maxZ);
    }
}
