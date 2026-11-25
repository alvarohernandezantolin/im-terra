using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Conjunto de puntos que se procesa por separado: los de nombre numérico o los de un mismo prefijo de letras.</summary>
    public class PointSet
    {
        /// <summary>Prefijo en mayúsculas (<c>A</c> en <c>A12</c>); <c>#</c> para nombres que empiezan por dígito sin ser numéricos; vacío en el numérico y en los sin nombre.</summary>
        public string Prefix = "";
        public bool Numeric;
        public List<PointRecord> Points = new List<PointRecord>();
    }

    /// <summary>Resultado de <see cref="PointSelector.Select"/>: el conjunto numérico (si lo hay) y después los alfanuméricos por prefijo.</summary>
    public class PointSelection
    {
        public List<PointSet> Sets = new List<PointSet>();
        public List<string> Warnings = new List<string>();
        /// <summary>Puntos que no entran por el rango o por no ser numéricos.</summary>
        public int Excluded;
    }

    /// <summary>
    /// Selección y orden de los puntos para dibujar por códigos (spec 010, RF-3 y RF-5): rango de números, orden numérico de los
    /// nombres (aunque vengan desordenados) y conjuntos alfanuméricos. Una línea nunca cruza de un conjunto a otro. Sin referencias de CAD.
    /// </summary>
    public static class PointSelector
    {
        /// <param name="from">Número inicial (vacío = sin límite). Solo dígitos; si no, se ignora con aviso.</param>
        /// <param name="to">Número final (vacío = sin límite). Si es menor que el inicial, se intercambian.</param>
        /// <param name="alphaSets">Con la opción, entran los nombres no numéricos aunque haya rango; sin ella, solo entran si no hay rango.</param>
        public static PointSelection Select(IEnumerable<PointRecord> points, string from, string to, bool alphaSets)
        {
            var res = new PointSelection();
            if (points == null) return res;

            string lo = Digits(from, "inicial", res), hi = Digits(to, "final", res);
            if (lo != null && hi != null && CompareNum(lo, hi) > 0) { string t = lo; lo = hi; hi = t; }
            bool hasRange = lo != null || hi != null;
            bool takeAlpha = alphaSets || !hasRange;

            var numeric = new List<Item>();
            var alpha = new Dictionary<string, List<Item>>(StringComparer.OrdinalIgnoreCase);
            int idx = 0;
            foreach (var p in points)
            {
                if (p == null) continue;
                var it = new Item { P = p, Index = idx++ };
                string name = p.Name;
                if (!string.IsNullOrEmpty(name) && AllDigits(name))
                {
                    it.Num = name.TrimStart('0');
                    if ((lo != null && CompareNum(it.Num, lo) < 0) || (hi != null && CompareNum(it.Num, hi) > 0)) { res.Excluded++; continue; }
                    numeric.Add(it);
                }
                else
                {
                    if (!takeAlpha) { res.Excluded++; continue; }
                    string prefix = Prefix(name, out string rest);
                    it.Rest = rest;
                    it.RestNum = rest.Length > 0 && AllDigits(rest) ? rest.TrimStart('0') : null;
                    if (!alpha.TryGetValue(prefix, out var list)) alpha[prefix] = list = new List<Item>();
                    list.Add(it);
                }
            }

            if (numeric.Count > 0)
            {
                numeric.Sort((a, b) => { int c = CompareNum(a.Num, b.Num); return c != 0 ? c : a.Index.CompareTo(b.Index); });
                res.Sets.Add(new PointSet { Numeric = true, Points = numeric.Select(x => x.P).ToList() });
            }
            foreach (string prefix in alpha.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                var list = alpha[prefix];
                list.Sort((a, b) =>
                {
                    int c;
                    if (a.RestNum != null && b.RestNum != null) c = CompareNum(a.RestNum, b.RestNum);
                    else if (a.RestNum != null) c = -1;
                    else if (b.RestNum != null) c = 1;
                    else c = string.Compare(a.Rest, b.Rest, StringComparison.OrdinalIgnoreCase);
                    return c != 0 ? c : a.Index.CompareTo(b.Index);
                });
                res.Sets.Add(new PointSet { Prefix = prefix.ToUpperInvariant(), Points = list.Select(x => x.P).ToList() });
            }
            return res;
        }

        class Item { public PointRecord P; public int Index; public string Num, Rest, RestNum; }

        static string Prefix(string name, out string rest)
        {
            if (string.IsNullOrEmpty(name)) { rest = ""; return ""; }
            int d = 0;
            while (d < name.Length && !(name[d] >= '0' && name[d] <= '9')) d++;
            if (d == 0) { rest = name; return "#"; }
            rest = name.Substring(d);
            return name.Substring(0, d);
        }

        static string Digits(string s, string which, PointSelection res)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            string t = s.Trim();
            if (!AllDigits(t)) { res.Warnings.Add("El punto " + which + " «" + t + "» no es un número: se ignora el límite."); return null; }
            string n = t.TrimStart('0');
            return n;
        }

        static bool AllDigits(string s)
        {
            for (int i = 0; i < s.Length; i++) if (s[i] < '0' || s[i] > '9') return false;
            return s.Length > 0;
        }

        /// <summary>Compara dos cadenas de dígitos ya sin ceros a la izquierda, sin convertirlas (cualquier longitud).</summary>
        static int CompareNum(string a, string b)
        {
            if (a.Length != b.Length) return a.Length.CompareTo(b.Length);
            return string.CompareOrdinal(a, b);
        }
    }
}
