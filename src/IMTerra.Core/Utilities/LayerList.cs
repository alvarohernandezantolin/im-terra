using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Listas de capas <c>.CAP</c> de el programa de referencia (spec 029b, RF-3): texto con una capa por línea, CRLF y salto final, sin cabecera [APP §37].
    /// </summary>
    public static class LayerList
    {
        /// <summary>Capas del texto: sin líneas vacías ni espacios sobrantes y sin repetidas (sin distinguir mayúsculas).</summary>
        public static List<string> Parse(string text)
        {
            var res = new List<string>();
            if (string.IsNullOrEmpty(text)) return res;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in text.Split('\n'))
            {
                string s = line.Trim();
                if (s.Length > 0 && seen.Add(s)) res.Add(s);
            }
            return res;
        }

        public static string ToText(IEnumerable<string> names)
        {
            var sb = new StringBuilder();
            foreach (string n in names) sb.Append(n).Append("\r\n");
            return sb.ToString();
        }

        public static List<string> Read(string path) { return Parse(File.ReadAllText(path, Encoding.Default)); }

        public static void Write(string path, IEnumerable<string> names)
        {
            File.WriteAllText(path, ToText(names), Encoding.Default);
        }

        /// <summary>Separa las capas pedidas entre las que existen en el dibujo (con su grafía) y las que no.</summary>
        public static void Resolve(IEnumerable<string> wanted, IEnumerable<string> existing, out List<string> found, out List<string> missing)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string e in existing) if (!map.ContainsKey(e)) map[e] = e;
            found = new List<string>(); missing = new List<string>();
            foreach (string w in wanted)
            {
                string real;
                if (map.TryGetValue(w, out real)) found.Add(real); else missing.Add(w);
            }
        }
    }
}
