using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Marca que lleva un código de punto detrás de un espacio (spec 010, RF-6, RF-7 y RF-10).</summary>
    public enum SuffixKind { None, Start, End, Close, ArcStart, ArcMid, ArcEnd, ArcClose }

    /// <summary>
    /// Sufijos de línea y de arco, configurables. Los valores por defecto son los de el programa de referencia (Configuración de Superficies, «Codificación»):
    /// inicio <c>I</c>, final <c>F</c>, cierre <c>C</c>; arcos: punto inicial <c>CI</c>, medio <c>CC</c>, final <c>CF</c> y cierre <c>CP</c>.
    /// Un valor vacío o nulo vale el de por defecto. No se distinguen mayúsculas de minúsculas.
    /// </summary>
    public class CodeSuffixes
    {
        public string Start = "I", End = "F", Close = "C", ArcStart = "CI", ArcMid = "CC", ArcEnd = "CF", ArcClose = "CP";

        static string Eff(string v, string def) => string.IsNullOrWhiteSpace(v) ? def : v.Trim();

        /// <summary>Tipo de sufijo de una palabra (<see cref="SuffixKind.None"/> si no es ninguno).</summary>
        public SuffixKind Classify(string token)
        {
            if (string.IsNullOrEmpty(token)) return SuffixKind.None;
            if (Is(token, Start, "I")) return SuffixKind.Start;
            if (Is(token, End, "F")) return SuffixKind.End;
            if (Is(token, Close, "C")) return SuffixKind.Close;
            if (Is(token, ArcStart, "CI")) return SuffixKind.ArcStart;
            if (Is(token, ArcMid, "CC")) return SuffixKind.ArcMid;
            if (Is(token, ArcEnd, "CF")) return SuffixKind.ArcEnd;
            if (Is(token, ArcClose, "CP")) return SuffixKind.ArcClose;
            return SuffixKind.None;
        }

        static bool Is(string token, string configured, string def) => string.Equals(token, Eff(configured, def), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Una parte de un código de punto (los códigos compuestos van separados por comas), ya interpretada.</summary>
    public class PointCodePart
    {
        /// <summary>Código real de la parte (sin sufijo y sin prefijo numérico), tal como viene en el punto.</summary>
        public string Code = "";
        /// <summary>Prefijo numérico (<c>1</c> en <c>1CAMINO</c>) o vacío.</summary>
        public string Prefix = "";
        public SuffixKind Suffix;
        /// <summary>Fila de la BDC que le corresponde, o null si el código no está definido.</summary>
        public CodeEntry Entry;
        /// <summary>Clave de agrupación de las líneas: prefijo y código real sin mayúsculas (<c>EJE1</c> y <c>EJE2</c> son grupos distintos aunque casen con <c>EJE*</c>).</summary>
        public string Key => Prefix + "|" + Code.ToUpperInvariant();
    }

    /// <summary>Interpretación del código de un punto frente a la BDC (spec 010, RF-4). Sin referencias de CAD.</summary>
    public static class CodeMatcher
    {
        /// <summary>
        /// Trocea el código de un punto en sus partes (separadas por comas), reconoce el sufijo de cada una (última palabra), y busca su
        /// fila en la BDC: sin distinguir mayúsculas, con <c>?</c> y <c>*</c>, la fila exacta antes que las de comodín y, con
        /// <paramref name="usePrefixes"/>, probando sin los dígitos iniciales si el código entero no está definido.
        /// </summary>
        public static List<PointCodePart> Resolve(string pointCode, IList<CodeEntry> table, CodeSuffixes suffixes, bool usePrefixes)
        {
            var res = new List<PointCodePart>();
            if (string.IsNullOrWhiteSpace(pointCode)) return res;
            var sfx = suffixes ?? new CodeSuffixes();
            foreach (string raw in pointCode.Split(','))
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                var p = new PointCodePart();
                int cut = part.LastIndexOfAny(new[] { ' ', '\t' });
                string code = part;
                if (cut > 0)
                {
                    string rest = part.Substring(0, cut).TrimEnd();
                    SuffixKind k = sfx.Classify(part.Substring(cut + 1));
                    if (rest.Length > 0 && k != SuffixKind.None) { code = rest; p.Suffix = k; }
                }
                p.Code = code;
                p.Entry = Find(table, code);
                if (p.Entry == null && usePrefixes)
                {
                    int d = 0;
                    while (d < code.Length && code[d] >= '0' && code[d] <= '9') d++;
                    if (d > 0 && d < code.Length)
                    {
                        string rem = code.Substring(d);
                        var e = Find(table, rem);
                        if (e != null) { p.Entry = e; p.Prefix = code.Substring(0, d); p.Code = rem; }
                    }
                }
                res.Add(p);
            }
            return res;
        }

        /// <summary>Fila de la BDC para un código: primero la que lo nombra tal cual y, si no, la primera con comodín que case.</summary>
        public static CodeEntry Find(IList<CodeEntry> table, string code)
        {
            if (table == null || string.IsNullOrEmpty(code)) return null;
            for (int i = 0; i < table.Count; i++)
                if (!table[i].HasWildcard && string.Equals(table[i].Code, code, StringComparison.OrdinalIgnoreCase)) return table[i];
            for (int i = 0; i < table.Count; i++)
                if (table[i].HasWildcard && WildcardMatch(table[i].Code, code)) return table[i];
            return null;
        }

        /// <summary><c>?</c> casa con un carácter y <c>*</c> con cualquier cadena (también vacía); no distingue mayúsculas.</summary>
        public static bool WildcardMatch(string pattern, string text)
        {
            if (pattern == null || text == null) return false;
            int p = 0, t = 0, star = -1, mark = 0;
            while (t < text.Length)
            {
                if (p < pattern.Length && pattern[p] == '*') { star = p++; mark = t; }
                else if (p < pattern.Length && (pattern[p] == '?' || char.ToUpperInvariant(pattern[p]) == char.ToUpperInvariant(text[t]))) { p++; t++; }
                else if (star >= 0) { p = star + 1; t = ++mark; }
                else return false;
            }
            while (p < pattern.Length && pattern[p] == '*') p++;
            return p == pattern.Length;
        }
    }
}
