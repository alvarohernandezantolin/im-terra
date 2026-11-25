using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Nombres de hoja, fichero y presentación (spec 029a, RF-8 y RF-10).</summary>
    public static class SheetNames
    {
        static readonly char[] FileBad = "<>:\"/\\|?*".ToCharArray();
        static readonly char[] LayoutBad = "<>/\\\":;?*|,=`".ToCharArray();

        static string Clean(string s, char[] bad)
        {
            var c = (s ?? "").ToCharArray();
            for (int i = 0; i < c.Length; i++) if (c[i] < 32 || Array.IndexOf(bad, c[i]) >= 0) c[i] = '_';
            return new string(c);
        }

        /// <summary>El prefijo no puede contener «:» ni «\» [MSG util.msg 8,1].</summary>
        public static bool ValidPrefix(string prefix) { return prefix == null || (prefix.IndexOf(':') < 0 && prefix.IndexOf('\\') < 0); }

        /// <summary>Nombre del fichero de una hoja: nombre elegido + texto de la hoja [APP §36] (con la extensión dada, por defecto <c>.dwg</c>).</summary>
        public static string FileName(string chosen, string label, string ext = ".dwg")
        {
            return Clean((chosen ?? "") + (label ?? ""), FileBad) + ext;
        }

        /// <summary>Nombre de la presentación de una hoja: el texto de la hoja, sin caracteres que el CAD no admite.</summary>
        public static string LayoutName(string label) { return Clean(label, LayoutBad); }

        /// <summary>Numera los nombres repetidos (sin distinguir mayúsculas): «m01», «m01_2», «m01_3»…</summary>
        public static List<string> Unique(IEnumerable<string> names)
        {
            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var res = new List<string>();
            foreach (var n in names)
            {
                int k;
                if (seen.TryGetValue(n, out k)) { k++; seen[n] = k; res.Add(n + "_" + k); }
                else { seen[n] = 1; res.Add(n); }
            }
            return res;
        }
    }
}
