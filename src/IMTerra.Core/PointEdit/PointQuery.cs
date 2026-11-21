using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Recinto de selección (rectángulo o polígono) para elegir puntos por ventana.</summary>
    public class PointWindow
    {
        public double[] X, Y;

        public static PointWindow Rect(double x1, double y1, double x2, double y2)
        {
            return new PointWindow { X = new[] { x1, x2, x2, x1 }, Y = new[] { y1, y1, y2, y2 } };
        }

        /// <summary>Punto dentro o sobre el borde (regla del número de cruces, con tolerancia en el borde).</summary>
        public bool Contains(double px, double py)
        {
            int n = X == null ? 0 : X.Length;
            if (n < 3) return false;
            bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = X[i], yi = Y[i], xj = X[j], yj = Y[j];
                // sobre el borde
                double cross = (px - xi) * (yj - yi) - (py - yi) * (xj - xi);
                if (Math.Abs(cross) < 1e-9 && px >= Math.Min(xi, xj) - 1e-9 && px <= Math.Max(xi, xj) + 1e-9
                    && py >= Math.Min(yi, yj) - 1e-9 && py <= Math.Max(yi, yj) + 1e-9) return true;
                if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }
    }

    /// <summary>
    /// Selección común de puntos (spec 021, RF-1): números (lista y rangos), código, nivel, capa, grupo, cotas y ventanas.
    /// Los criterios que se indican se combinan con «y»; sin ningún criterio se seleccionan todos. El resultado sale en el orden
    /// de los nombres (<see cref="PointNames"/>).
    /// </summary>
    public class PointQuery
    {
        /// <summary>Lista de números: «5-35, 7, A3». Los rangos numéricos se expanden a los puntos existentes; otro texto es un nombre exacto.</summary>
        public string Numbers;
        /// <summary>Códigos (comodines <c>?</c> y <c>*</c>, varios separados por comas). <c>null</c> no filtra; vacío elige los puntos sin código.</summary>
        public string Code;
        public List<int> Levels;
        /// <summary>Capas (comodines, varias separadas por comas).</summary>
        public string Layer;
        public double? ZFrom, ZTo;
        /// <summary>Nombres de los puntos de un grupo (<see cref="PointGroups"/>); <c>null</c> no filtra.</summary>
        public ISet<string> GroupNames;
        public List<PointWindow> Windows;
        /// <summary>Elige los puntos que NO cumplen los criterios.</summary>
        public bool Invert;

        public bool HasCriteria
        {
            get
            {
                return !string.IsNullOrWhiteSpace(Numbers) || Code != null || (Levels != null && Levels.Count > 0) || !string.IsNullOrWhiteSpace(Layer)
                    || ZFrom.HasValue || ZTo.HasValue || GroupNames != null || (Windows != null && Windows.Count > 0);
            }
        }

        class Token { public string Name, From, To; public int Hits; }

        static List<Token> ParseNumbers(string spec)
        {
            var res = new List<Token>();
            if (string.IsNullOrWhiteSpace(spec)) return res;
            foreach (string raw in spec.Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = raw.Trim();
                int dash = t.IndexOf('-');
                if (dash > 0 && dash < t.Length - 1 && t.IndexOf('-', dash + 1) < 0)
                {
                    string a = t.Substring(0, dash), b = t.Substring(dash + 1);
                    if (PointNames.IsNumeric(a) && PointNames.IsNumeric(b))
                    {
                        if (PointNames.CompareDigits(a, b) > 0) { string s = a; a = b; b = s; }
                        res.Add(new Token { From = a, To = b });
                        continue;
                    }
                }
                res.Add(new Token { Name = t });
            }
            return res;
        }

        static bool CodeMatches(string patterns, string code)
        {
            code = (code ?? "").Trim();
            if (patterns.Trim().Length == 0) return code.Length == 0;
            var parts = code.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            foreach (string pat in patterns.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                if (CodeMatcher.WildcardMatch(pat, code)) return true;
                foreach (string part in parts)
                {
                    if (CodeMatcher.WildcardMatch(pat, part)) return true;
                    int sp = part.IndexOf(' ');
                    if (sp > 0 && CodeMatcher.WildcardMatch(pat, part.Substring(0, sp))) return true; // sin el sufijo (I, F, C…)
                }
            }
            return false;
        }

        static bool LayerMatches(string patterns, string layer)
        {
            foreach (string pat in patterns.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0))
                if (CodeMatcher.WildcardMatch(pat, layer ?? "")) return true;
            return false;
        }

        /// <summary>Elige los puntos; los avisos (números que no existen) se añaden a <paramref name="warnings"/>.</summary>
        public List<EditPoint> Apply(IEnumerable<EditPoint> points, List<string> warnings = null)
        {
            var all = PointNames.Sort(points);
            var tokens = ParseNumbers(Numbers);
            double? zlo = ZFrom, zhi = ZTo;
            if (zlo.HasValue && zhi.HasValue && zlo.Value > zhi.Value) { var s = zlo; zlo = zhi; zhi = s; }
            bool useLevels = Levels != null && Levels.Count > 0;
            var chosen = new List<EditPoint>();
            foreach (var p in all)
            {
                bool ok = true;
                if (tokens.Count > 0)
                {
                    bool hit = false;
                    foreach (var t in tokens)
                    {
                        bool m = t.Name != null
                            ? string.Equals(p.Name, t.Name, StringComparison.OrdinalIgnoreCase)
                            : PointNames.IsNumeric(p.Name) && PointNames.CompareDigits(p.Name, t.From) >= 0 && PointNames.CompareDigits(p.Name, t.To) <= 0;
                        if (m) { t.Hits++; hit = true; }
                    }
                    ok = hit;
                }
                if (ok && Code != null) ok = CodeMatches(Code, p.Code);
                if (ok && useLevels) ok = Levels.Contains(p.Level);
                if (ok && !string.IsNullOrWhiteSpace(Layer)) ok = LayerMatches(Layer, p.Layer);
                if (ok && (zlo.HasValue || zhi.HasValue))
                    ok = p.HasZ && (!zlo.HasValue || p.Z >= zlo.Value) && (!zhi.HasValue || p.Z <= zhi.Value);
                if (ok && GroupNames != null) ok = GroupNames.Contains(p.Name);
                if (ok && Windows != null && Windows.Count > 0) ok = Windows.Any(w => w.Contains(p.X, p.Y));
                if (ok != Invert) chosen.Add(p);
            }
            if (warnings != null)
                foreach (var t in tokens.Where(t => t.Hits == 0))
                    warnings.Add(t.Name != null ? "El punto '" + t.Name + "' no existe." : "No hay puntos entre " + t.From + " y " + t.To + ".");
            return chosen;
        }
    }
}
