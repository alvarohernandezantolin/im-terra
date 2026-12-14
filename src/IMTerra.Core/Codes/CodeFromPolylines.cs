using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Polilínea para <see cref="CodeFromPolylines"/>: el nombre de su capa y sus vértices en planta.</summary>
    public sealed class CodePolyline
    {
        public readonly string Layer;
        /// <summary>Coordenadas X, Y alternas de los vértices.</summary>
        public readonly List<double> Coords = new List<double>();

        public CodePolyline(string layer) { Layer = layer ?? ""; }

        public void AddVertex(double x, double y) { Coords.Add(x); Coords.Add(y); }

        public int VertexCount => Coords.Count / 2;
    }

    /// <summary>
    /// *Asignar Códigos a partir de Polilíneas* (spec 055, RF-2; Funciones_probadas §71): el nombre de la capa de la polilínea pasa a ser
    /// el código de los puntos que están a ≤ la tolerancia, <b>en planta</b>, de alguno de sus <b>vértices</b> (no de los tramos, como
    /// el programa de referencia). Sin referencias de CAD.
    /// </summary>
    public static class CodeFromPolylines
    {
        public const string Separator = ", ";

        /// <summary>Mensaje de el programa de referencia para una tolerancia no válida, o <c>null</c> si vale.</summary>
        public static string ValidateTolerance(double tolerance)
        {
            if (tolerance == 0) return "La tolerancia debe ser distinta de 0";
            if (!(tolerance > 0)) return "La tolerancia debe ser positiva";
            return null;
        }

        /// <summary>
        /// Con <paramref name="add"/> falso (*Sustituir*), el código pasa a ser las capas de las polilíneas cercanas, en el orden de la
        /// lista y sin repetir, unidas con «, »; con verdadero (*Añadir*), cada capa se añade al final con «, » si el punto no la tiene
        /// ya (spec 055, D-3: el programa de referencia la repite). Las polilíneas de menos de dos vértices se ignoran. Solo entran los que cambian.
        /// </summary>
        public static EditResult Assign(IEnumerable<EditPoint> points, IList<CodePolyline> polylines, double tolerance, bool add)
        {
            var r = new EditResult();
            string err = ValidateTolerance(tolerance);
            if (err != null) { r.Warnings.Add(err + "."); return r; }

            var pts = points.ToList();
            r.Selected = pts.Count;
            // Índice en planta de los puntos: celdas del tamaño de la tolerancia
            var cells = new Dictionary<long, List<int>>(LongKeyComparer.Instance);
            for (int i = 0; i < pts.Count; i++)
            {
                long k = Key(Cell(pts[i].X, tolerance), Cell(pts[i].Y, tolerance));
                List<int> l;
                if (!cells.TryGetValue(k, out l)) { l = new List<int>(); cells[k] = l; }
                l.Add(i);
            }
            double tol2 = tolerance * tolerance + 1e-18;
            var layersOf = new List<string>[pts.Count];
            int used = 0;
            foreach (var pl in polylines ?? new List<CodePolyline>())
            {
                if (pl == null || pl.VertexCount < 2 || string.IsNullOrEmpty(pl.Layer)) continue;
                used++;
                for (int v = 0; v + 1 < pl.Coords.Count; v += 2)
                {
                    double x = pl.Coords[v], y = pl.Coords[v + 1];
                    long cx = Cell(x, tolerance), cy = Cell(y, tolerance);
                    for (long i = cx - 1; i <= cx + 1; i++)
                        for (long j = cy - 1; j <= cy + 1; j++)
                        {
                            List<int> l;
                            if (!cells.TryGetValue(Key(i, j), out l)) continue;
                            foreach (int idx in l)
                            {
                                double dx = pts[idx].X - x, dy = pts[idx].Y - y;
                                if (dx * dx + dy * dy > tol2) continue;
                                var ls = layersOf[idx] ?? (layersOf[idx] = new List<string>());
                                if (!ls.Any(s => string.Equals(s, pl.Layer, StringComparison.OrdinalIgnoreCase))) ls.Add(pl.Layer);
                            }
                        }
                }
            }
            for (int i = 0; i < pts.Count; i++)
            {
                var ls = layersOf[i];
                if (ls == null) continue;
                string code = add ? ls.Aggregate(pts[i].Code ?? "", AddCode) : string.Join(Separator, ls);
                if (code == (pts[i].Code ?? "")) continue;
                var q = pts[i].Clone();
                q.Code = code;
                r.Modified.Add(q);
            }
            r.Info.Add(r.Modified.Count + (r.Modified.Count == 1 ? " código asignado." : " códigos asignados."));
            if (used == 0) r.Warnings.Add("Ninguna polilínea con dos vértices o más.");
            return r;
        }

        /// <summary>Añade <paramref name="code"/> al final con «, » salvo que ya esté (comparando el código base de cada componente).</summary>
        public static string AddCode(string current, string code)
        {
            string cur = (current ?? "").Trim();
            if (string.IsNullOrEmpty(code)) return cur;
            if (cur.Length == 0) return code;
            string want = CodeLevels.BaseCode(code);
            foreach (string part in cur.Split(','))
                if (string.Equals(CodeLevels.BaseCode(part), want, StringComparison.OrdinalIgnoreCase)) return cur;
            return cur + Separator + code;
        }

        static long Cell(double v, double size) { return (long)Math.Floor(v / size); }
        static long Key(long ix, long iy) { unchecked { return ix * 1000003L + iy; } }
    }
}
