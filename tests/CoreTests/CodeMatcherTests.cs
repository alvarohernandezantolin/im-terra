using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static List<CodeEntry> MatcherTable(params string[] codes)
        {
            // Cada código con su tipo tras «:» (P bloque, L línea); sin tipo = línea
            var l = new List<CodeEntry>();
            foreach (string c in codes)
            {
                var p = c.Split(':');
                l.Add(new CodeEntry { Code = p[0], Kind = p.Length > 1 && p[1] == "P" ? CodeKind.Block : CodeKind.Line, Layer = p[0].Replace("*", "").Replace("?", "") });
            }
            return l;
        }

        static string PartText(PointCodePart p) => p.Code + "/" + p.Prefix + "/" + p.Suffix + "/" + (p.Entry == null ? "-" : p.Entry.Code);

        /// <summary>Spec 010, RF-4: comodines, mayúsculas, compuestos, sufijos y prefijos numéricos del código de un punto.</summary>
        static void TestCodeMatcher()
        {
            var suf = new CodeSuffixes();
            var tabla = MatcherTable("BT", "BR*:P", "EJE*", "CAMINO", "CAS:P", "LBI", "ARBOL:P", "A?C", "3D");

            // Comodines
            Check(CodeMatcher.WildcardMatch("BR*", "BR1") && CodeMatcher.WildcardMatch("BR*", "br") && CodeMatcher.WildcardMatch("BR*", "BRxyz"), "BR* casa con BR1, br y BRxyz");
            Check(!CodeMatcher.WildcardMatch("BR*", "B") && !CodeMatcher.WildcardMatch("BR*", "XBR1"), "BR* no casa con B ni XBR1");
            Check(CodeMatcher.WildcardMatch("A?C", "ABC") && !CodeMatcher.WildcardMatch("A?C", "AC") && !CodeMatcher.WildcardMatch("A?C", "ABBC"), "A?C: un carácter exacto");
            Check(CodeMatcher.WildcardMatch("*", "") && CodeMatcher.WildcardMatch("*", "lo que sea") && CodeMatcher.WildcardMatch("*1", "BR1") && CodeMatcher.WildcardMatch("B*1*", "BXX1YY"), "* en cualquier posición");
            Check(CodeMatcher.WildcardMatch("BT", "bt") && !CodeMatcher.WildcardMatch("BT", "BTT") && !CodeMatcher.WildcardMatch("", "x") && CodeMatcher.WildcardMatch("", ""), "sin comodines: igualdad sin mayúsculas");
            Check(CodeMatcher.WildcardMatch("ñ*", "ÑANDÚ") && CodeMatcher.WildcardMatch("**a", "xa"), "acentos y asteriscos repetidos");

            // Un código sin sufijo
            var r = CodeMatcher.Resolve("BT", tabla, suf, true);
            Check(r.Count == 1 && PartText(r[0]) == "BT//None/BT", "BT: " + (r.Count > 0 ? PartText(r[0]) : "nada"));
            Check(r[0].Key == "|BT", "clave de agrupación: " + r[0].Key);

            // Sufijos, con mayúsculas y minúsculas y varios espacios
            string[] casos = { "BT I", "bt i", "BT   I", "BT\tI" };
            foreach (string c in casos) { r = CodeMatcher.Resolve(c, tabla, suf, true); Check(r.Count == 1 && r[0].Suffix == SuffixKind.Start && r[0].Entry != null && r[0].Key == "|BT", "«" + c + "»: " + (r.Count > 0 ? PartText(r[0]) : "nada")); }
            var sufijos = new Dictionary<string, SuffixKind> { { "I", SuffixKind.Start }, { "F", SuffixKind.End }, { "C", SuffixKind.Close }, { "CI", SuffixKind.ArcStart }, { "CC", SuffixKind.ArcMid }, { "CF", SuffixKind.ArcEnd }, { "CP", SuffixKind.ArcClose } };
            foreach (var kv in sufijos)
            {
                r = CodeMatcher.Resolve("EJE1 " + kv.Key, tabla, suf, true);
                Check(r.Count == 1 && r[0].Suffix == kv.Value && r[0].Code == "EJE1", "EJE1 " + kv.Key + ": " + (r.Count > 0 ? PartText(r[0]) : "nada"));
            }

            // Compuestos: cada parte por separado y el sufijo queda en la parte a la que afecta
            r = CodeMatcher.Resolve("LBI I,CAS", tabla, suf, true);
            Check(r.Count == 2 && PartText(r[0]) == "LBI//Start/LBI" && PartText(r[1]) == "CAS//None/CAS", "LBI I,CAS: " + string.Join(" ; ", r.Select(PartText)));
            r = CodeMatcher.Resolve("PTE,LTE I", tabla, suf, true);
            Check(r.Count == 2 && PartText(r[0]) == "PTE//None/-" && PartText(r[1]) == "LTE//Start/-", "PTE,LTE I (sin definición): " + string.Join(" ; ", r.Select(PartText)));
            r = CodeMatcher.Resolve(" LBI ,, CAS C ,", tabla, suf, true);
            Check(r.Count == 2 && r[0].Code == "LBI" && r[1].Code == "CAS" && r[1].Suffix == SuffixKind.Close, "partes vacías y espacios: " + string.Join(" ; ", r.Select(PartText)));

            // Comodines de la BDC y clave por código real
            r = CodeMatcher.Resolve("br2", tabla, suf, true);
            Check(r.Count == 1 && r[0].Entry.Code == "BR*" && r[0].Code == "br2" && r[0].Key == "|BR2", "br2 casa con BR*: " + PartText(r[0]));
            var e1 = CodeMatcher.Resolve("EJE1 I", tabla, suf, true)[0];
            var e2 = CodeMatcher.Resolve("EJE2", tabla, suf, true)[0];
            Check(e1.Entry == e2.Entry && e1.Key != e2.Key, "EJE1 y EJE2 comparten fila pero no grupo: " + e1.Key + " / " + e2.Key);

            // La fila exacta gana sobre el comodín, esté donde esté
            var t2 = MatcherTable("A*", "AB", "A?");
            Check(CodeMatcher.Find(t2, "AB").Code == "AB", "exacta antes que comodín");
            Check(CodeMatcher.Find(t2, "AC").Code == "A*", "entre comodines, el primero del fichero");
            Check(CodeMatcher.Find(t2, "ZZ") == null && CodeMatcher.Find(t2, "") == null && CodeMatcher.Find(t2, null) == null, "sin coincidencia, vacío y nulo");
            Check(CodeMatcher.Find(MatcherTable("BT", "bt"), "Bt").Code == "BT", "dos exactas: la primera");

            // Prefijos numéricos
            r = CodeMatcher.Resolve("1CAMINO", tabla, suf, true);
            Check(r.Count == 1 && PartText(r[0]) == "CAMINO/1/None/CAMINO" && r[0].Key == "1|CAMINO", "1CAMINO: " + PartText(r[0]));
            r = CodeMatcher.Resolve("12camino I", tabla, suf, true);
            Check(r.Count == 1 && r[0].Prefix == "12" && r[0].Suffix == SuffixKind.Start && r[0].Entry.Code == "CAMINO" && r[0].Key == "12|CAMINO", "12camino I: " + PartText(r[0]));
            r = CodeMatcher.Resolve("1CAMINO", tabla, suf, false);
            Check(r.Count == 1 && r[0].Entry == null && r[0].Prefix == "" && r[0].Code == "1CAMINO", "sin prefijos, 1CAMINO no está en la BDC: " + PartText(r[0]));
            r = CodeMatcher.Resolve("3D", tabla, suf, true);
            Check(r.Count == 1 && r[0].Prefix == "" && r[0].Entry.Code == "3D", "un código que ya está en la BDC no se parte: " + PartText(r[0]));
            r = CodeMatcher.Resolve("123", tabla, suf, true);
            Check(r.Count == 1 && r[0].Entry == null && r[0].Prefix == "", "solo dígitos: sin prefijo: " + PartText(r[0]));
            r = CodeMatcher.Resolve("2XYZ", tabla, suf, true);
            Check(r.Count == 1 && r[0].Entry == null && r[0].Prefix == "" && r[0].Code == "2XYZ", "prefijo con resto sin definición: se conserva el código entero: " + PartText(r[0]));

            // Códigos con espacios internos y palabras sueltas
            r = CodeMatcher.Resolve("PTE LTE", tabla, suf, true);
            Check(r.Count == 1 && r[0].Code == "PTE LTE" && r[0].Suffix == SuffixKind.None, "código con espacio: " + PartText(r[0]));
            r = CodeMatcher.Resolve("PTE LTE I", tabla, suf, true);
            Check(r.Count == 1 && r[0].Code == "PTE LTE" && r[0].Suffix == SuffixKind.Start, "código con espacio y sufijo: " + PartText(r[0]));
            r = CodeMatcher.Resolve("I", tabla, suf, true);
            Check(r.Count == 1 && r[0].Code == "I" && r[0].Suffix == SuffixKind.None, "«I» solo es un código, no un sufijo: " + PartText(r[0]));

            // Vacíos
            foreach (string vacio in new[] { null, "", "   ", ",", " , , " })
                Check(CodeMatcher.Resolve(vacio, tabla, suf, true).Count == 0, "código vacío «" + vacio + "»");
            Check(CodeMatcher.Resolve("BT", null, suf, true).Count == 1 && CodeMatcher.Resolve("BT", new List<CodeEntry>(), suf, true)[0].Entry == null, "sin tabla");

            // Sufijos configurables
            var mis = new CodeSuffixes { Start = "ini", End = "fin", Close = "cie", ArcStart = "ai", ArcMid = "am", ArcEnd = "af", ArcClose = "ac" };
            r = CodeMatcher.Resolve("BT INI", tabla, mis, true);
            Check(r.Count == 1 && r[0].Suffix == SuffixKind.Start && r[0].Code == "BT", "sufijo propio INI: " + PartText(r[0]));
            r = CodeMatcher.Resolve("BT I", tabla, mis, true);
            Check(r.Count == 1 && r[0].Suffix == SuffixKind.None && r[0].Code == "BT I" && r[0].Entry == null, "con sufijos propios, «I» deja de serlo: " + PartText(r[0]));
            foreach (var kv in new Dictionary<string, SuffixKind> { { "fin", SuffixKind.End }, { "cie", SuffixKind.Close }, { "ai", SuffixKind.ArcStart }, { "am", SuffixKind.ArcMid }, { "af", SuffixKind.ArcEnd }, { "ac", SuffixKind.ArcClose } })
                Check(CodeMatcher.Resolve("BT " + kv.Key, tabla, mis, true)[0].Suffix == kv.Value, "sufijo propio " + kv.Key);
            var sinSufijos = new CodeSuffixes { Start = "", End = null, Close = " " };
            r = CodeMatcher.Resolve("BT I", tabla, sinSufijos, true);
            Check(r[0].Suffix == SuffixKind.Start, "los sufijos vacíos o nulos se ignoran y los demás siguen con su valor por defecto: " + PartText(r[0]));
            Check(CodeMatcher.Resolve("BT F", tabla, sinSufijos, true)[0].Suffix == SuffixKind.End, "F por defecto cuando End es nulo");
        }
    }
}
