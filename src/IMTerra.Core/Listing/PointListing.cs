using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Listado de puntos (spec 009, RF-1): los campos pedidos, en su orden, con las cabeceras y la alineación del listado de
    /// el programa de referencia (Nombre y Código a la izquierda; Coord. X, Y y Z a la derecha con 3 decimales por defecto) y ordenado por
    /// nombre: primero los nombres numéricos de menor a mayor y después el resto (sin distinguir mayúsculas), con orden estable.
    /// </summary>
    public static class PointListing
    {
        public static ListingTable Build(IEnumerable<PointRecord> points, IList<PointField> fields, int decimalsXY = 3, int decimalsZ = 3, bool sortByName = true)
        {
            var t = new ListingTable("LISTADO DE PUNTOS");
            var used = new List<PointField>();
            foreach (var f in fields)
            {
                if (f == PointField.Ignorar) continue;
                used.Add(f);
                switch (f)
                {
                    case PointField.Nombre: t.Columns.Add(new ListingColumn("Nombre")); break;
                    case PointField.X: t.Columns.Add(new ListingColumn("Coord. X", ListingAlign.Right, decimalsXY)); break;
                    case PointField.Y: t.Columns.Add(new ListingColumn("Coord. Y", ListingAlign.Right, decimalsXY)); break;
                    case PointField.Z: t.Columns.Add(new ListingColumn("Coord. Z", ListingAlign.Right, decimalsZ)); break;
                    case PointField.Codigo: t.Columns.Add(new ListingColumn("Código")); break;
                }
            }
            var list = points.ToList();
            if (sortByName)
            {
                var ordered = list.Select((p, i) => new { p, i }).OrderBy(x => Key(x.p.Name), new NameComparer()).ThenBy(x => x.i).Select(x => x.p);
                list = ordered.ToList();
            }
            foreach (var p in list)
            {
                var row = new object[used.Count];
                for (int c = 0; c < used.Count; c++)
                {
                    switch (used[c])
                    {
                        case PointField.Nombre: row[c] = p.Name ?? ""; break;
                        case PointField.X: row[c] = p.X; break;
                        case PointField.Y: row[c] = p.Y; break;
                        case PointField.Z: row[c] = p.Z; break;
                        case PointField.Codigo: row[c] = p.Code ?? ""; break;
                    }
                }
                t.Rows.Add(row);
            }
            return t;
        }

        static string Key(string name) { return name ?? ""; }

        sealed class NameComparer : IComparer<string>
        {
            public int Compare(string a, string b)
            {
                long na, nb;
                bool ia = long.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out na);
                bool ib = long.TryParse(b, NumberStyles.None, CultureInfo.InvariantCulture, out nb);
                if (ia && ib) return na.CompareTo(nb);
                if (ia) return -1;
                if (ib) return 1;
                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
