using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Índice de puntos en planta para saber si ya hay uno a menos de una tolerancia (spec 053, D-2: 1 mm, como el programa de referencia, que no crea un punto a
    /// 0,7 mm de otro y sí a 1,3 mm). Celdas del tamaño de la tolerancia: cada consulta mira las 9 celdas vecinas, sin coste cuadrático.
    /// </summary>
    public sealed class NearPointIndex
    {
        readonly double _tol, _tol2;
        readonly Dictionary<long, List<double>> _cells = new Dictionary<long, List<double>>(LongKeyComparer.Instance);

        public NearPointIndex(double tolerance)
        {
            if (!(tolerance > 0)) throw new ArgumentOutOfRangeException("tolerance");
            _tol = tolerance; _tol2 = tolerance * tolerance;
        }

        public int Count { get; private set; }

        static long Key(long ix, long iy) { unchecked { return ix * 1000003L + iy; } }

        /// <summary>¿Hay un punto a ≤ la tolerancia en planta?</summary>
        public bool Contains(double x, double y)
        {
            long cx = (long)Math.Floor(x / _tol), cy = (long)Math.Floor(y / _tol);
            for (long i = cx - 1; i <= cx + 1; i++)
                for (long j = cy - 1; j <= cy + 1; j++)
                {
                    List<double> l;
                    if (!_cells.TryGetValue(Key(i, j), out l)) continue;
                    for (int k = 0; k < l.Count; k += 2)
                    {
                        double dx = l[k] - x, dy = l[k + 1] - y;
                        if (dx * dx + dy * dy <= _tol2 + 1e-18) return true;
                    }
                }
            return false;
        }

        /// <summary>Añade el punto aunque haya otro cerca.</summary>
        public void Add(double x, double y)
        {
            long key = Key((long)Math.Floor(x / _tol), (long)Math.Floor(y / _tol));
            List<double> l;
            if (!_cells.TryGetValue(key, out l)) { l = new List<double>(2); _cells[key] = l; }
            l.Add(x); l.Add(y);
            Count++;
        }

        /// <summary>Añade el punto si no hay otro a ≤ la tolerancia; devuelve si lo ha añadido.</summary>
        public bool TryAdd(double x, double y)
        {
            if (Contains(x, y)) return false;
            Add(x, y);
            return true;
        }
    }
}
