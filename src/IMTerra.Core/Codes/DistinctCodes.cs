using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una fila del *Listado de Códigos Diferentes*.</summary>
    public sealed class DistinctCode
    {
        public string Code = "";
        /// <summary>Apariciones (un punto con el código dos veces cuenta dos, como el programa de referencia).</summary>
        public int Count;
        public bool InBdc;
        public string Description = "";
        /// <summary>Fila de la BDC que le corresponde (con comodín, la del patrón), o <c>null</c>.</summary>
        public CodeEntry Entry;
    }

    /// <summary>
    /// *Listado de Códigos Diferentes* (spec 055, RF-3; Funciones_probadas §71): cada componente de los códigos (separados por comas), sin
    /// espacios alrededor, cortado en su primer espacio, en mayúsculas y <b>sin dígitos iniciales</b> (`1BT` cuenta como `BT`); sin los
    /// vacíos; orden alfabético. Sin referencias de CAD.
    /// </summary>
    public static class DistinctCodes
    {
        /// <summary>Forma con la que se agrupa un componente; un código que es todo números se deja tal cual.</summary>
        public static string Normalize(string component)
        {
            string c = CodeLevels.BaseCode(component).ToUpperInvariant();
            int d = 0;
            while (d < c.Length && c[d] >= '0' && c[d] <= '9') d++;
            return d > 0 && d < c.Length ? c.Substring(d) : c;
        }

        public static List<DistinctCode> Count(IEnumerable<string> codes, IList<CodeEntry> table)
        {
            var map = new Dictionary<string, DistinctCode>(StringComparer.Ordinal);
            foreach (string code in codes ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(code)) continue;
                foreach (string part in code.Split(','))
                {
                    string c = Normalize(part);
                    if (c.Length == 0) continue;
                    DistinctCode d;
                    if (!map.TryGetValue(c, out d))
                    {
                        var e = CodeMatcher.Find(table, c);
                        d = new DistinctCode { Code = c, InBdc = e != null, Description = e?.Description ?? "", Entry = e };
                        map[c] = d;
                    }
                    d.Count++;
                }
            }
            return map.Values.OrderBy(d => d.Code, StringComparer.Ordinal).ToList();
        }

        /// <summary>Vuelve a mirar si cada código está en la BDC (tras añadir filas).</summary>
        public static void Refresh(IList<DistinctCode> list, IList<CodeEntry> table)
        {
            foreach (var d in list)
            {
                var e = CodeMatcher.Find(table, d.Code);
                d.InBdc = e != null; d.Description = e?.Description ?? ""; d.Entry = e;
            }
        }

        /// <summary>El listado para guardarlo en CSV o en texto de ancho fijo, como los de `ITPUNLIST`.</summary>
        public static ListingTable ToListing(IEnumerable<DistinctCode> list)
        {
            var t = new ListingTable("Listado de códigos diferentes");
            t.Columns.Add(new ListingColumn("N. Puntos", ListingAlign.Right, 0));
            t.Columns.Add(new ListingColumn("Código"));
            t.Columns.Add(new ListingColumn("BDC"));
            t.Columns.Add(new ListingColumn("Descripción en BDC"));
            foreach (var d in list) t.AddRow(d.Count, d.Code, d.InBdc ? "Sí" : "No", d.Description ?? "");
            return t;
        }
    }
}
