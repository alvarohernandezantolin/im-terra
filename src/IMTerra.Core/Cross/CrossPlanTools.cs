using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Un punto designado sobre un perfil dibujado y su posición en planta.</summary>
    public sealed class CrossPlanPoint
    {
        public double Pk, Offset, X, Y, Z;
        /// <summary>Posición del punto designado en el dibujo del perfil.</summary>
        public double DrawX, DrawY;
    }

    /// <summary>
    /// Transversales ▸ Dibujo ▸ <i>Proyectar Puntos en Planta</i> (spec 063b, RF-6, D-14; §83): un punto designado sobre un perfil dibujado (desplazamiento
    /// y cota con el marco del perfil) pasa a planta con el eje: X, Y en el PK del perfil desplazados a la derecha (positivo) o a la izquierda, y Z = cota.
    /// </summary>
    public static class CrossProjectPlan
    {
        public static CrossPlanPoint Point(PlanAxis axis, DrawnProfile p, double drawX, double drawY)
        {
            double off = drawX - p.AxisX, z = p.ZOf(drawY);
            var a = AxisQuery.PointAt(axis, p.Pk);
            double az = (a.Azimuth + 100) * Math.PI / 200;
            return new CrossPlanPoint { Pk = p.Pk, Offset = off, X = a.X + off * Math.Sin(az), Y = a.Y + off * Math.Cos(az), Z = z, DrawX = drawX, DrawY = drawY };
        }

        /// <summary>El «LISTADO DE PUNTOS» de el programa de referencia: P.K., RET, Coord. X, Coord. Y y Coord. Z con 3 decimales.</summary>
        public static ListingTable ToTable(IEnumerable<CrossPlanPoint> points)
        {
            var t = new ListingTable("LISTADO DE PUNTOS");
            foreach (var h in new[] { "P.K.", "RET", "Coord. X", "Coord. Y", "Coord. Z" }) t.Columns.Add(new ListingColumn(h, ListingAlign.Right, 3));
            foreach (var q in points) t.AddRow(q.Pk, q.Offset, q.X, q.Y, q.Z);
            return t;
        }
    }

    /// <summary>Polilínea que añade <i>Añadir Perfiles al Dibujo</i> a un perfil de la matriz.</summary>
    public sealed class CrossAddLine
    {
        public int Number;
        public double Pk;
        public List<XYZ> Points = new List<XYZ>();
    }

    /// <summary>
    /// Transversales ▸ Dibujo ▸ <i>Añadir Perfiles al Dibujo</i> (spec 063b, RF-4; §83): los perfiles de otro <c>.TRA</c> sobre una matriz ya dibujada, uno por
    /// perfil cuyo PK esté en el fichero, con el marco de ese perfil (x = eje + desplazamiento; y con la escala vertical). Los PK del fichero que no están en
    /// la matriz se avisan (plan P-2).
    /// </summary>
    public static class CrossAddPlan
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static List<CrossAddLine> Build(IList<DrawnProfile> matrix, TraDocument doc, double tolerance, List<string> warnings)
        {
            var res = new List<CrossAddLine>();
            var unused = new List<double>();
            foreach (var prof in doc.Profiles)
            {
                var p = matrix.FirstOrDefault(m => Math.Abs(m.Pk - prof.Pk) <= tolerance);
                if (p == null) { unused.Add(prof.Pk); continue; }
                if (prof.Points.Count < 2) continue;
                var line = new CrossAddLine { Number = p.Number, Pk = p.Pk };
                foreach (var q in prof.Points) line.Points.Add(new XYZ(p.AxisX + q.Offset, p.YOf(q.Elevation), 0));
                res.Add(line);
            }
            if (unused.Count > 0 && warnings != null)
                warnings.Add(unused.Count + " perfiles del fichero no están en la matriz dibujada (PK " + string.Join(", ", unused.Take(8).Select(v => v.ToString("0.###", Inv))) + (unused.Count > 8 ? "…" : "") + ").");
            return res;
        }
    }
}
