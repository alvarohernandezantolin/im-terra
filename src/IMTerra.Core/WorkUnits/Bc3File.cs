using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Un concepto de una base de precios BC3: unidad de obra, capítulo o descompuesto (spec 032c, RF-1).</summary>
    public sealed class PriceConcept
    {
        /// <summary>Código tal como figura en la base (los capítulos acaban en «#» y la raíz en «##»).</summary>
        public string Code = "", Unit = "", Summary = "";
        public double Price;
        public int Type;
        /// <summary>Capítulo de primer nivel al que pertenece (código sin «#» y resumen); vacío si no cuelga de ninguno.</summary>
        public string ChapterCode = "", ChapterName = "";
        /// <summary>Descomposición (~D): hijos con factor y rendimiento; la cantidad de un hijo es factor × rendimiento.</summary>
        public readonly List<PriceChild> Children = new List<PriceChild>();
        public bool IsChapter { get { return Code.EndsWith("#", StringComparison.Ordinal); } }
        public bool IsRoot { get { return Code.EndsWith("##", StringComparison.Ordinal); } }
    }

    /// <summary>Un hijo de la descomposición de un concepto (~D): código sin «#», factor y rendimiento.</summary>
    public sealed class PriceChild
    {
        public string Code = "";
        public double Factor = 1, Yield = 1;
        public double Quantity { get { return Factor * Yield; } }
    }

    /// <summary>Base de precios leída de un fichero BC3 (FIEBDC-3).</summary>
    public sealed class PriceBase
    {
        public string Name = "";
        readonly Dictionary<string, PriceConcept> _byCode = new Dictionary<string, PriceConcept>(StringComparer.OrdinalIgnoreCase);
        public readonly List<PriceConcept> Concepts = new List<PriceConcept>();

        internal void Add(PriceConcept c)
        {
            if (_byCode.ContainsKey(c.Code)) return; // el primero manda
            _byCode[c.Code] = c;
            Concepts.Add(c);
        }

        /// <summary>Concepto por código (sin distinguir mayúsculas); null si no existe.</summary>
        public PriceConcept Find(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            PriceConcept c;
            return _byCode.TryGetValue(code.Trim(), out c) ? c : null;
        }

        /// <summary>Unidades de obra (no capítulos) cuyo código o resumen contiene el texto; como mucho <paramref name="max"/>.</summary>
        public List<PriceConcept> Search(string text, int max = 200)
        {
            var res = new List<PriceConcept>();
            if (string.IsNullOrWhiteSpace(text)) return res;
            string t = text.Trim();
            foreach (var c in Concepts)
            {
                if (c.IsChapter) continue;
                if (c.Code.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0 || c.Summary.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    res.Add(c);
                    if (res.Count >= max) break;
                }
            }
            return res;
        }

        public int ChapterCount { get { return Concepts.Count(c => c.IsChapter && !c.IsRoot); } }
    }

    /// <summary>
    /// Lector tolerante de bases de precios BC3 (FIEBDC-3/2012, cp1252; spec 032c, RF-1): solo interpreta <c>~C</c> (concepto: código, unidad, resumen, precio, tipo) y
    /// <c>~D</c> (descomposición: hijos con factor y rendimiento) para obtener la jerarquía de capítulos; el resto de registros (<c>~V ~K ~T ~L ~A ~M …</c>) se ignora.
    /// Un registro puede ocupar varias líneas.
    /// </summary>
    public static class Bc3File
    {
        public static PriceBase Read(string path)
        {
            return Parse(File.ReadAllText(path, Encoding.GetEncoding(1252)), path);
        }

        static double Number(string s, string file, int line, string what)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) return 0;
            double v;
            if (!double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || double.IsNaN(v) || double.IsInfinity(v))
                throw new RoadFormatException(file, line, what + " no válido: «" + s + "»");
            return v;
        }

        public static PriceBase Parse(string text, string fileName)
        {
            var pb = new PriceBase();
            var parents = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var childrenOf = new Dictionary<string, List<PriceChild>>(StringComparer.OrdinalIgnoreCase);
            var records = new List<KeyValuePair<int, string>>();
            var sb = new StringBuilder();
            int startLine = 0, ln = 0;
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                ln++;
                if (raw.Length > 0 && raw[0] == '~')
                {
                    if (sb.Length > 0) records.Add(new KeyValuePair<int, string>(startLine, sb.ToString()));
                    sb.Clear(); sb.Append(raw); startLine = ln;
                }
                else if (sb.Length > 0) sb.Append(raw);
            }
            if (sb.Length > 0) records.Add(new KeyValuePair<int, string>(startLine, sb.ToString()));

            foreach (var rec in records)
            {
                string r = rec.Value;
                if (r.Length < 2) continue;
                char kind = r[1];
                string[] f = r.Substring(2).Split('|');
                // f[0] queda vacío (entre «~C» y la primera barra)
                if (kind == 'V' && f.Length > 3) pb.Name = f[1].Trim();
                else if (kind == 'C')
                {
                    if (f.Length < 5) throw new RoadFormatException(fileName, rec.Key, "concepto sin código, unidad, resumen y precio");
                    string code = f[1].Split('\\')[0].Trim();
                    if (code.Length == 0) throw new RoadFormatException(fileName, rec.Key, "concepto sin código");
                    var c = new PriceConcept
                    {
                        Code = code, Unit = f[2].Trim(), Summary = f[3].Trim(),
                        Price = Number(f[4].Split('\\')[0], fileName, rec.Key, "precio"),
                        Type = f.Length > 6 && f[6].Trim().Length > 0 ? (int)Number(f[6].Split('\\')[0], fileName, rec.Key, "tipo") : 0
                    };
                    pb.Add(c);
                }
                else if (kind == 'D')
                {
                    if (f.Length < 3) continue;
                    string parent = f[1].Trim().TrimEnd('#');
                    string[] ch = f[2].Split('\\');
                    for (int i = 0; i + 2 < ch.Length + 2 && i < ch.Length; i += 3)
                    {
                        string child = ch[i].Trim().TrimEnd('#'); // en ~D los códigos de capítulo van sin «#»
                        if (child.Length == 0) continue;
                        List<string> list;
                        if (!parents.TryGetValue(child, out list)) { list = new List<string>(); parents[child] = list; }
                        list.Add(parent);
                        List<PriceChild> kids;
                        if (!childrenOf.TryGetValue(parent, out kids)) { kids = new List<PriceChild>(); childrenOf[parent] = kids; }
                        double fac = 1, yld = 1;
                        if (i + 1 < ch.Length && ch[i + 1].Trim().Length > 0) fac = Number(ch[i + 1], fileName, rec.Key, "factor");
                        if (i + 2 < ch.Length && ch[i + 2].Trim().Length > 0) yld = Number(ch[i + 2], fileName, rec.Key, "rendimiento");
                        kids.Add(new PriceChild { Code = child, Factor = fac, Yield = yld });
                    }
                }
            }

            // capítulo de primer nivel de cada concepto: se sube por la jerarquía hasta el capítulo cuyo padre es la raíz (o no tiene padre)
            var chapterByKey = new Dictionary<string, PriceConcept>(StringComparer.OrdinalIgnoreCase);
            foreach (var c0 in pb.Concepts) if (c0.IsChapter && !c0.IsRoot) chapterByKey[c0.Code.TrimEnd('#')] = c0;
            Func<string, PriceConcept> top = null;
            top = code =>
            {
                string cur = code; var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                PriceConcept found = null;
                while (cur != null && seen.Add(cur))
                {
                    PriceConcept c;
                    chapterByKey.TryGetValue(cur, out c);
                    if (c != null) found = c;
                    List<string> ps;
                    cur = parents.TryGetValue(cur, out ps) && ps.Count > 0 ? ps[0] : null;
                }
                return found;
            };
            foreach (var c in pb.Concepts)
            {
                List<PriceChild> kids;
                if (childrenOf.TryGetValue(c.Code.TrimEnd('#'), out kids)) c.Children.AddRange(kids);
                if (c.IsRoot) continue;
                var t = top(c.Code.TrimEnd('#'));
                if (t != null) { c.ChapterCode = t.Code.TrimEnd('#'); c.ChapterName = t.Summary; }
            }
            return pb;
        }
    }
}
