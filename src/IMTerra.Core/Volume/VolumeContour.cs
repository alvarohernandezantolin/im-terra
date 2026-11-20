using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Contorno de la cubicación: uno o varios anillos con regla par-impar (lo que queda dentro de un número impar
    /// de anillos está dentro; las islas se restan solas). Se evalúa por filas de nodos: para cada Y se calculan los
    /// cortes de los anillos y cada nodo se resuelve con una búsqueda binaria.
    /// </summary>
    internal sealed class VolumeContour
    {
        readonly List<XYZ[]> _rings = new List<XYZ[]>();
        double[] _xs = new double[16];
        int _n;

        /// <summary>Valida los anillos y crea el contorno; null si no hay anillos.</summary>
        public static VolumeContour Create(IList<List<XYZ>> rings)
        {
            if (rings == null || rings.Count == 0) return null;
            var c = new VolumeContour();
            foreach (var ring in rings)
            {
                if (ring == null || ring.Count < 3)
                    throw new VolumeException("El contorno no es válido: cada anillo necesita al menos 3 vértices.");
                foreach (var p in ring)
                    if (double.IsNaN(p.X) || double.IsNaN(p.Y) || double.IsInfinity(p.X) || double.IsInfinity(p.Y))
                        throw new VolumeException("El contorno no es válido: hay un vértice con coordenadas no finitas.");
                c._rings.Add(ring.ToArray());
            }
            return c;
        }

        /// <summary>Prepara los cortes de los anillos con la recta horizontal de ordenada <paramref name="y"/>.</summary>
        public void SetRow(double y)
        {
            _n = 0;
            foreach (var ring in _rings)
                for (int i = 0, j = ring.Length - 1; i < ring.Length; j = i++)
                {
                    double yi = ring[i].Y, yj = ring[j].Y;
                    if ((yi > y) == (yj > y)) continue;
                    double xc = (ring[j].X - ring[i].X) * (y - yi) / (yj - yi) + ring[i].X;
                    if (_n == _xs.Length) Array.Resize(ref _xs, _n * 2);
                    _xs[_n++] = xc;
                }
            Array.Sort(_xs, 0, _n);
        }

        /// <summary>Si el punto (x, fila actual) está dentro: número impar de cortes a su derecha.</summary>
        public bool Inside(double x)
        {
            int lo = 0, hi = _n; // primer corte con xc > x
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (_xs[mid] > x) hi = mid; else lo = mid + 1;
            }
            return ((_n - lo) & 1) == 1;
        }

        /// <summary>Resuelve una fila de nodos: <c>inside[i]</c> es si el nodo (xs[i], y) queda dentro.</summary>
        public void ResolveRow(double y, double[] xs, bool[] inside)
        {
            SetRow(y);
            for (int i = 0; i < xs.Length; i++) inside[i] = Inside(xs[i]);
        }
    }
}
