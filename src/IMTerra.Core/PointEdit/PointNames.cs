using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Orden y comparación de nombres de punto (spec 021): los numéricos primero y por valor; después el resto en orden natural.</summary>
    public static class PointNames
    {
        /// <summary>Nombre formado solo por dígitos (como el 5, el 007 o un número muy largo).</summary>
        public static bool IsNumeric(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < name.Length; i++)
                if (name[i] < '0' || name[i] > '9') return false;
            return true;
        }

        /// <summary>Compara dos cadenas de dígitos por su valor sin convertirlas (admite ceros a la izquierda y números enormes).</summary>
        public static int CompareDigits(string a, string b)
        {
            string x = a.TrimStart('0'), y = b.TrimStart('0');
            if (x.Length != y.Length) return x.Length < y.Length ? -1 : 1;
            return string.CompareOrdinal(x, y);
        }

        /// <summary>Orden de los nombres: numéricos antes que el resto; dentro del resto, orden natural sin distinguir mayúsculas.</summary>
        public static int Compare(string a, string b)
        {
            a = a ?? ""; b = b ?? "";
            bool na = IsNumeric(a), nb = IsNumeric(b);
            if (na != nb) return na ? -1 : 1;
            if (na)
            {
                int c = CompareDigits(a, b);
                return c != 0 ? c : string.CompareOrdinal(a, b);
            }
            return Natural(a, b);
        }

        static int Natural(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                bool da = char.IsDigit(a[i]), db = char.IsDigit(b[j]);
                if (da && db)
                {
                    int i2 = i, j2 = j;
                    while (i2 < a.Length && char.IsDigit(a[i2])) i2++;
                    while (j2 < b.Length && char.IsDigit(b[j2])) j2++;
                    int c = CompareDigits(a.Substring(i, i2 - i), b.Substring(j, j2 - j));
                    if (c != 0) return c;
                    i = i2; j = j2;
                }
                else if (da != db) return da ? -1 : 1;
                else
                {
                    int c = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            if (i < a.Length) return 1;
            if (j < b.Length) return -1;
            return string.CompareOrdinal(a, b);
        }

        /// <summary>Ordena los puntos por nombre (estable: los nombres iguales conservan su orden).</summary>
        public static List<EditPoint> Sort(IEnumerable<EditPoint> points)
        {
            return points.OrderBy(p => p, Comparer<EditPoint>.Create((p, q) => Compare(p.Name, q.Name))).ToList();
        }
    }
}
