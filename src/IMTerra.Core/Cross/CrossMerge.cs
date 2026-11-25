using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Unir, concatenar, recortar, comparar, ajustar a un longitudinal e insertar polilíneas (spec 034a, RF-8 y RF-9). Sin oráculo de el programa de referencia: reglas del
    /// manual ([REF Perfiles_transversales §3.34-§3.39]) probadas con ejemplos numéricos; los puntos que el manual no fija están marcados en cada método.
    /// </summary>
    public static class CrossMerge
    {
        const double PkTol = 1e-3;

        static TraProfile Find(TraDocument d, double pk) { return d.Profiles.FirstOrDefault(p => Math.Abs(p.Pk - pk) <= PkTol); }

        /// <summary>
        /// Unir dos <c>.TRA</c> (RF-8): en cada PK del primero que también está en el segundo, el segundo se inserta en el primero y se eliminan del
        /// primero los vértices que quedan dentro del intervalo de distancias del segundo («Completar perfiles»). Con <paramref name="verticalSlopes"/> la unión
        /// se hace con un talud vertical: se añade en cada extremo del segundo un vértice del primero (cota interpolada) a la misma distancia.
        /// Los PK que solo están en el segundo se ignoran (el resultado tiene los PK del primero). [NECESITA ACLARACIÓN: el manual no dice qué hace con ellos.]
        /// </summary>
        public static TraDocument Join(TraDocument first, TraDocument second, bool verticalSlopes)
        {
            if (first == null || first.Profiles.Count == 0 || second == null || second.Profiles.Count == 0) throw new ArgumentException("Los dos ficheros deben tener perfiles.");
            var res = CrossEdit.Clone(first);
            foreach (var p in res.Profiles)
            {
                var q = Find(second, p.Pk);
                if (q == null || q.Points.Count == 0) continue;
                double lo = q.Points.Min(t => t.Offset), hi = q.Points.Max(t => t.Offset);
                var outside = p.Points.Where(t => t.Offset < lo - 1e-9 || t.Offset > hi + 1e-9).ToList();
                var result = new List<TraPoint>();
                result.AddRange(outside.Where(t => t.Offset < lo));
                if (verticalSlopes && p.Points.Count > 0) result.Add(new TraPoint { Offset = lo, Elevation = ZAt(p.Points, lo), Layer = p.Points[0].Layer });
                result.AddRange(q.Points.Select(t => new TraPoint { Offset = t.Offset, Elevation = t.Elevation, Layer = t.Layer }));
                if (verticalSlopes && p.Points.Count > 0) result.Add(new TraPoint { Offset = hi, Elevation = ZAt(p.Points, hi), Layer = p.Points[0].Layer });
                result.AddRange(outside.Where(t => t.Offset > hi));
                p.Points.Clear(); p.Points.AddRange(result);
            }
            return res;
        }

        /// <summary>Concatena varios <c>.TRA</c> (RF-8): perfiles por PK creciente y, en los PK comunes, la mezcla de todos los vértices ordenados por distancia.</summary>
        public static TraDocument Concatenate(IList<TraDocument> docs)
        {
            if (docs == null || docs.Count == 0) throw new ArgumentException("Indique al menos un fichero.");
            var res = new TraDocument();
            res.HeaderLines.AddRange(docs[0].HeaderLines);
            foreach (var d in docs)
                foreach (var p in d.Profiles)
                {
                    var t = Find(res, p.Pk);
                    if (t == null) { t = new TraProfile { Pk = p.Pk }; res.Profiles.Add(t); }
                    foreach (var v in p.Points) t.Points.Add(new TraPoint { Offset = v.Offset, Elevation = v.Elevation, Layer = v.Layer });
                }
            res.Profiles.Sort((a, b) => a.Pk.CompareTo(b.Pk));
            foreach (var p in res.Profiles)
            {
                var sorted = p.Points.Select((v, i) => new { v, i }).OrderBy(x => x.v.Offset).ThenBy(x => x.i).Select(x => x.v).ToList();
                p.Points.Clear(); p.Points.AddRange(sorted);
            }
            return res;
        }

        /// <summary>
        /// Compara dos <c>.TRA</c> (RF-8): por cada PK común y cada distancia de cualquiera de los dos perfiles dentro del tramo común, la cota de
        /// cada uno (interpolada) y su diferencia <b>Cota Tra.1 − Cota Tra.2</b>. [NECESITA ACLARACIÓN: el signo de la diferencia no consta en el manual.]
        /// </summary>
        public static ListingTable Compare(TraDocument a, TraDocument b)
        {
            if (a == null || b == null) throw new ArgumentNullException();
            var t = new ListingTable("COMPARACIÓN DE PERFILES TRANSVERSALES");
            t.Columns.Add(new ListingColumn("P.K.", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Distancia", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Tra.1", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Cota Tra.2", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Dif.Cota", ListingAlign.Right, 3));
            foreach (var p in a.Profiles)
            {
                var q = Find(b, p.Pk);
                if (q == null || p.Points.Count < 2 || q.Points.Count < 2) continue;
                double lo = Math.Max(p.Points.Min(v => v.Offset), q.Points.Min(v => v.Offset));
                double hi = Math.Min(p.Points.Max(v => v.Offset), q.Points.Max(v => v.Offset));
                var offs = p.Points.Select(v => v.Offset).Concat(q.Points.Select(v => v.Offset)).Where(o => o >= lo - 1e-9 && o <= hi + 1e-9).OrderBy(o => o).ToList();
                double last = double.NaN;
                foreach (double o in offs)
                {
                    if (!double.IsNaN(last) && o - last < 1e-6) continue;
                    last = o;
                    double z1 = ZAt(p.Points, o), z2 = ZAt(q.Points, o);
                    t.AddRow(p.Pk, o, z1, z2, z1 - z2);
                }
            }
            return t;
        }

        /// <summary>
        /// Ajusta las cotas a un longitudinal (RF-9). Con <paramref name="moveWholeSection"/> la cota del eje pasa a ser la del longitudinal en ese PK y todos
        /// los vértices se desplazan la misma diferencia; si no, solo se asigna la cota al vértice del eje. La cota del longitudinal se interpola; los PK fuera
        /// del longitudinal no cambian [REF §3.38].
        /// </summary>
        public static TraDocument AdjustToProfile(TraDocument doc, LonDocument lon, bool moveWholeSection)
        {
            if (doc == null || doc.Profiles.Count == 0) throw new ArgumentException("El fichero de transversales no tiene perfiles.");
            if (lon == null || lon.Points.Count < 2) throw new ArgumentException("El longitudinal necesita al menos dos puntos.");
            var res = CrossEdit.Clone(doc);
            foreach (var p in res.Profiles)
            {
                if (p.Points.Count == 0) continue;
                double z;
                if (!LonZ(lon, p.Pk, out z)) continue;
                var axis = p.Points.FirstOrDefault(v => Math.Abs(v.Offset) < CrossGenerate.AxisTolerance);
                if (moveWholeSection)
                {
                    double zAxis = axis != null ? axis.Elevation : ZAt(p.Points, 0);
                    double delta = z - zAxis;
                    foreach (var v in p.Points) v.Elevation += delta;
                }
                else if (axis != null) axis.Elevation = z;
                else
                {
                    var nv = new TraPoint { Offset = 0, Elevation = z, Layer = p.Points[0].Layer };
                    int i = p.Points.FindIndex(v => v.Offset > 0);
                    p.Points.Insert(i < 0 ? p.Points.Count : i, nv);
                }
            }
            return res;
        }

        /// <summary>
        /// Recorta cada perfil con polilíneas en planta (RF-8): el corte se limita a la intersección más cercana a cada lado del eje y se añade un vértice
        /// (cota interpolada) en cada corte; sin intersección a un lado no se recorta ese lado [REF §3.36].
        /// </summary>
        public static TraDocument TrimByPolylines(TraDocument doc, PlanAxis axis, IList<IList<XYZ>> polylines)
        {
            if (doc == null || doc.Profiles.Count == 0) throw new ArgumentException("El fichero de transversales no tiene perfiles.");
            if (polylines == null || polylines.Count == 0) throw new ArgumentException("Indique al menos una polilínea.");
            var res = CrossEdit.Clone(doc);
            foreach (var p in res.Profiles)
            {
                if (p.Points.Count < 2) continue;
                double omin = p.Points.Min(v => v.Offset), omax = p.Points.Max(v => v.Offset);
                var cuts = Cuts(axis, p.Pk, omin, omax, polylines);
                double? left = cuts.Where(c => c.Offset < 0).Select(c => (double?)c.Offset).OrderByDescending(x => x).FirstOrDefault();
                double? right = cuts.Where(c => c.Offset > 0).Select(c => (double?)c.Offset).OrderBy(x => x).FirstOrDefault();
                if (left == null && right == null) continue;
                var keep = new List<TraPoint>();
                string code = p.Points[0].Layer;
                if (left != null) keep.Add(new TraPoint { Offset = left.Value, Elevation = ZAt(p.Points, left.Value), Layer = code });
                foreach (var v in p.Points)
                    if ((left == null || v.Offset > left.Value + 1e-9) && (right == null || v.Offset < right.Value - 1e-9)) keep.Add(v);
                if (right != null) keep.Add(new TraPoint { Offset = right.Value, Elevation = ZAt(p.Points, right.Value), Layer = code });
                p.Points.Clear(); p.Points.AddRange(keep);
            }
            return res;
        }

        /// <summary>Inserta en cada perfil un vértice con código <c>POL</c> donde lo cruzan polilíneas 3D (RF-9; [REF §3.39]), con la cota de la polilínea.</summary>
        public static TraDocument InsertPolylines(TraDocument doc, PlanAxis axis, IList<IList<XYZ>> polylines)
        {
            if (doc == null || doc.Profiles.Count == 0) throw new ArgumentException("El fichero de transversales no tiene perfiles.");
            if (polylines == null || polylines.Count == 0) throw new ArgumentException("Indique al menos una polilínea.");
            var res = CrossEdit.Clone(doc);
            foreach (var p in res.Profiles)
            {
                if (p.Points.Count < 2) continue;
                double omin = p.Points.Min(v => v.Offset), omax = p.Points.Max(v => v.Offset);
                foreach (var c in Cuts(axis, p.Pk, omin, omax, polylines))
                {
                    int i = p.Points.FindIndex(v => v.Offset > c.Offset);
                    p.Points.Insert(i < 0 ? p.Points.Count : i, new TraPoint { Offset = c.Offset, Elevation = c.Z, Layer = "POL" });
                }
            }
            return res;
        }

        sealed class Cut { public double Offset, Z; }

        /// <summary>Cruces de la perpendicular al eje en <paramref name="pk"/> (de <paramref name="omin"/> a <paramref name="omax"/>) con las polilíneas, en planta.</summary>
        static List<Cut> Cuts(PlanAxis axis, double pk, double omin, double omax, IList<IList<XYZ>> polylines)
        {
            var res = new List<Cut>();
            AxisPoint ap = AxisQuery.PointAt(axis, Math.Min(Math.Max(pk, axis.StartPk), axis.EndPk));
            double az = AxisMath.GonToRad(ap.Azimuth);
            double nx = -Math.Cos(az), ny = Math.Sin(az); // normal a la izquierda
            // posición(o) = P − n·o  (o < 0 a la izquierda)
            double ax = ap.X - nx * omin, ay = ap.Y - ny * omin, bx = ap.X - nx * omax, by = ap.Y - ny * omax;
            double rx = bx - ax, ry = by - ay;
            foreach (var poly in polylines)
                for (int j = 0; j + 1 < poly.Count; j++)
                {
                    double px = poly[j].X, py = poly[j].Y, sx = poly[j + 1].X - px, sy = poly[j + 1].Y - py;
                    double den = rx * sy - ry * sx;
                    if (Math.Abs(den) < 1e-12) continue;
                    double qx = px - ax, qy = py - ay;
                    double t = (qx * sy - qy * sx) / den, u = (qx * ry - qy * rx) / den;
                    if (t < -1e-9 || t > 1 + 1e-9 || u < -1e-9 || u > 1 + 1e-9) continue;
                    res.Add(new Cut { Offset = omin + t * (omax - omin), Z = poly[j].Z + u * (poly[j + 1].Z - poly[j].Z) });
                }
            return res;
        }

        /// <summary>Cota interpolada en una distancia (los vértices están ordenados por distancia); fuera del perfil, la del extremo más cercano.</summary>
        static double ZAt(IList<TraPoint> pts, double offset)
        {
            if (pts.Count == 0) return double.NaN;
            if (offset <= pts[0].Offset) return pts[0].Elevation;
            if (offset >= pts[pts.Count - 1].Offset) return pts[pts.Count - 1].Elevation;
            for (int i = 0; i + 1 < pts.Count; i++)
                if (offset >= pts[i].Offset && offset <= pts[i + 1].Offset)
                {
                    double dx = pts[i + 1].Offset - pts[i].Offset;
                    return dx < 1e-12 ? pts[i].Elevation : pts[i].Elevation + (pts[i + 1].Elevation - pts[i].Elevation) * (offset - pts[i].Offset) / dx;
                }
            return pts[pts.Count - 1].Elevation;
        }

        /// <summary>Cota del longitudinal en un PK por interpolación lineal; falso fuera de su rango.</summary>
        static bool LonZ(LonDocument lon, double pk, out double z)
        {
            z = double.NaN;
            var pts = lon.Points;
            if (pk < pts[0].Pk - PkTol || pk > pts[pts.Count - 1].Pk + PkTol) return false;
            for (int i = 0; i + 1 < pts.Count; i++)
                if (pk >= pts[i].Pk - PkTol && pk <= pts[i + 1].Pk + PkTol)
                {
                    double dx = pts[i + 1].Pk - pts[i].Pk;
                    z = dx <= 0 ? pts[i].Elevation : pts[i].Elevation + (pts[i + 1].Elevation - pts[i].Elevation) * (pk - pts[i].Pk) / dx;
                    return true;
                }
            z = pts[pts.Count - 1].Elevation;
            return true;
        }
    }
}
