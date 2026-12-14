using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Comparador de claves de arista (dos índices de vértice en un entero largo) con una mezcla de bits: el predeterminado
    /// (<c>lo ^ hi</c>) agrupa en pocas cubetas las aristas de mallas numeradas con orden (rejillas, barridos) y la construcción
    /// de vecinos se vuelve cuadrática.
    /// </summary>
    sealed class LongKeyComparer : IEqualityComparer<long>
    {
        public static readonly LongKeyComparer Instance = new LongKeyComparer();
        public bool Equals(long a, long b) { return a == b; }
        public int GetHashCode(long x)
        {
            unchecked
            {
                ulong z = (ulong)x;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return (int)(z ^ (z >> 31));
            }
        }
    }
}
