using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>«Listado de Prospecciones» (spec 048, RF-5): Nombre, X, Y, Z y una columna por capa en el orden elegido, como el programa de referencia (§64).</summary>
    public static class BoreholeListing
    {
        /// <summary>Las capas que hay en los puntos, en orden natural (UG2 antes que UG10), cada una con el primer nombre escrito.</summary>
        public static List<string> AllLayers(IEnumerable<BoreholePoint> points)
        {
            var res = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in points)
                foreach (string l in p.Layers.Layers)
                    if (seen.Add(l)) res.Add(l);
            res.Sort(StakeOut.NaturalCompare);
            return res;
        }

        /// <summary>La tabla con los puntos que tengan alguna de las capas elegidas, por nombre; la casilla queda vacía donde falte.</summary>
        public static ListingTable Build(IEnumerable<BoreholePoint> points, IList<string> layers)
        {
            if (layers == null || layers.Count == 0) throw new SurfaceException("Elija al menos una capa de geotecnia.");
            var t = new ListingTable("Listado de Prospecciones");
            t.Columns.Add(new ListingColumn("Nombre", ListingAlign.Right));
            foreach (string h in new[] { "X", "Y", "Z" }) t.Columns.Add(new ListingColumn(h, ListingAlign.Right, 3));
            foreach (string l in layers) t.Columns.Add(new ListingColumn(l, ListingAlign.Right, 3));
            var rows = points.Where(p => layers.Any(l => { double d; return p.Layers.TryGet(l, out d); })).ToList();
            rows.Sort((a, b) => StakeOut.NaturalCompare(a.Name ?? "", b.Name ?? ""));
            foreach (var p in rows)
            {
                var cells = new List<object> { p.Name ?? "", p.X, p.Y, double.IsNaN(p.Z) ? null : (object)p.Z };
                foreach (string l in layers)
                {
                    double d;
                    cells.Add(p.Layers.TryGet(l, out d) ? (object)d : null);
                }
                t.AddRow(cells.ToArray());
            }
            return t;
        }
    }
}
