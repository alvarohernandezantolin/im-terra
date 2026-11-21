using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    public class MergeSkip
    {
        public EditPoint Point;
        public bool NameExists, CoordinateExists;

        /// <summary>Razón como la muestra el programa de referencia en «Puntos No Importados» («Coordenada existente en el dibujo») y, además, el nombre repetido.</summary>
        public string Reason
        {
            get
            {
                if (NameExists && CoordinateExists) return "Nombre y coordenada existentes en el dibujo";
                return CoordinateExists ? "Coordenada existente en el dibujo" : "Nombre existente en el dibujo";
            }
        }
    }

    public class MergeResult : EditResult
    {
        public List<MergeSkip> Skipped = new List<MergeSkip>();
        public int Read;
        /// <summary>Como el resumen de el programa de referencia («4 puntos leídos, 107 puntos definidos»).</summary>
        public int Defined;
    }

    /// <summary>
    /// Mezclar puntos al importar (spec 021, RF-9). Solo se añaden los puntos cuyo <b>nombre</b> y cuyas <b>coordenadas X, Y</b>
    /// no existen ya (en el dibujo ni antes en el mismo fichero); los existentes no se modifican. el programa de referencia descarta en silencio los
    /// nombres repetidos e informa de las coordenadas repetidas (§25.8); aquí se informan los dos motivos.
    /// </summary>
    public static class MergeOps
    {
        /// <summary>Distancia (en X y en Y) por debajo de la cual dos puntos tienen «la misma coordenada».</summary>
        public const double DefaultTolerance = 0.001;

        public static MergeResult Apply(IEnumerable<EditPoint> existing, IEnumerable<EditPoint> incoming, double tolerance = DefaultTolerance)
        {
            var r = new MergeResult();
            if (!(tolerance > 0)) tolerance = DefaultTolerance;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var grid = new Dictionary<long, List<EditPoint>>();
            int existingCount = 0;
            foreach (var p in existing)
            {
                existingCount++;
                if (!string.IsNullOrEmpty(p.Name)) names.Add(p.Name);
                Index(grid, p, tolerance);
            }
            foreach (var p in incoming)
            {
                r.Read++;
                bool byName = !string.IsNullOrEmpty(p.Name) && names.Contains(p.Name);
                bool byCoord = Near(grid, p, tolerance);
                if (byName || byCoord)
                {
                    r.Skipped.Add(new MergeSkip { Point = p, NameExists = byName, CoordinateExists = byCoord });
                    continue;
                }
                var q = p.Clone();
                r.Added.Add(q);
                if (!string.IsNullOrEmpty(q.Name)) names.Add(q.Name);
                Index(grid, q, tolerance);
            }
            r.Selected = r.Read;
            r.Defined = existingCount + r.Added.Count;
            r.Info.Add(r.Read + " puntos leídos, " + r.Defined + " puntos definidos.");
            foreach (var s in r.Skipped) r.Warnings.Add("Punto " + (string.IsNullOrEmpty(s.Point.Name) ? "(sin nombre)" : s.Point.Name) + " no importado: " + s.Reason + ".");
            return r;
        }

        static long Key(long x, long y) { return unchecked(x * 73856093L ^ y * 19349663L); }

        static void Index(Dictionary<long, List<EditPoint>> grid, EditPoint p, double tol)
        {
            long k = Key((long)Math.Floor(p.X / tol), (long)Math.Floor(p.Y / tol));
            List<EditPoint> l;
            if (!grid.TryGetValue(k, out l)) grid[k] = l = new List<EditPoint>();
            l.Add(p);
        }

        static bool Near(Dictionary<long, List<EditPoint>> grid, EditPoint p, double tol)
        {
            long cx = (long)Math.Floor(p.X / tol), cy = (long)Math.Floor(p.Y / tol);
            for (long ix = cx - 1; ix <= cx + 1; ix++)
                for (long iy = cy - 1; iy <= cy + 1; iy++)
                {
                    List<EditPoint> l;
                    if (!grid.TryGetValue(Key(ix, iy), out l)) continue;
                    foreach (var q in l)
                        if (Math.Abs(p.X - q.X) <= tol && Math.Abs(p.Y - q.Y) <= tol) return true;
                }
            return false;
        }
    }
}
