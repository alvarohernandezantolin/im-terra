using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    public class FilterOptions
    {
        /// <summary>Distancia mínima entre puntos: los que están más cerca de otro ya conservado se eliminan.</summary>
        public double MinDistance;
        /// <summary>Distancia 3D (si los dos puntos tienen cota; si no, en planta).</summary>
        public bool Use3D;
        /// <summary>Capa a la que se mueven los sobrantes en vez de borrarlos (vacío = borrar).</summary>
        public string MoveToLayer = "";
    }

    public class FilterResult : EditResult
    {
        /// <summary>Puntos que entraron, los sobrantes y los que quedan válidos («n puntos, m eliminados, k válidos»).</summary>
        public int Total, Removed, Valid;

        public string Summary
        {
            get { return Total + " puntos, " + Removed + " eliminados, " + Valid + " válidos"; }
        }
    }

    /// <summary>
    /// Filtrar puntos por distancia (spec 021, RF-8). De cada conjunto de puntos más cercanos que la distancia mínima se
    /// <b>conserva el de menor número</b> (en cadena: se recorren por orden de nombre y un punto se elimina si ya hay uno conservado
    /// a menos de la distancia). La búsqueda usa una rejilla espacial (celda = distancia), así que cuesta O(n).
    /// </summary>
    public static class PointFilter
    {
        public static FilterResult Apply(IEnumerable<EditPoint> points, FilterOptions o)
        {
            var r = new FilterResult();
            var sorted = PointNames.Sort(points);
            r.Total = r.Selected = sorted.Count;
            double d = o.MinDistance;
            if (!(d > 0) || double.IsInfinity(d))
            {
                r.Valid = r.Total;
                if (!(d > 0)) r.Warnings.Add("La distancia mínima debe ser mayor que 0.");
                r.Info.Add(r.Summary);
                return r;
            }

            var grid = new Dictionary<long, List<int>>();
            var kept = new List<EditPoint>();
            var removed = new List<EditPoint>();
            double d2 = d * d;
            foreach (var p in sorted)
            {
                long cx = (long)Math.Floor(p.X / d), cy = (long)Math.Floor(p.Y / d);
                bool near = false;
                for (long ix = cx - 1; ix <= cx + 1 && !near; ix++)
                    for (long iy = cy - 1; iy <= cy + 1 && !near; iy++)
                    {
                        List<int> cell;
                        if (!grid.TryGetValue(Key(ix, iy), out cell)) continue;
                        foreach (int k in cell)
                        {
                            var q = kept[k];
                            double dx = p.X - q.X, dy = p.Y - q.Y, dd = dx * dx + dy * dy;
                            if (o.Use3D && p.HasZ && q.HasZ) { double dz = p.Z - q.Z; dd += dz * dz; }
                            if (dd < d2) { near = true; break; }
                        }
                    }
                if (near) { removed.Add(p); continue; }
                List<int> own;
                long key = Key(cx, cy);
                if (!grid.TryGetValue(key, out own)) grid[key] = own = new List<int>();
                own.Add(kept.Count);
                kept.Add(p);
            }

            r.Removed = removed.Count;
            r.Valid = kept.Count;
            if (string.IsNullOrWhiteSpace(o.MoveToLayer)) r.Erased.AddRange(removed);
            else
            {
                foreach (var p in removed)
                {
                    if (string.Equals(p.Layer, o.MoveToLayer, StringComparison.Ordinal)) continue;
                    var q = p.Clone();
                    q.Layer = o.MoveToLayer;
                    r.Modified.Add(q);
                }
                if (r.Modified.Count > 0) r.AddLayer(o.MoveToLayer);
            }
            r.Info.Add(r.Summary);
            return r;
        }

        static long Key(long x, long y) { return unchecked(x * 73856093L ^ y * 19349663L); }
    }
}
