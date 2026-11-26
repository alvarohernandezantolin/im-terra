using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Rasante del enlace (spec 032d, RF-4): por defecto una recta con la cota de cada vial en su tangencia en los extremos y un vértice en el P.K. intermedio (como
    /// «Calcular Rasante del Enlace» de el programa de referencia), con vértices insertados donde el eje de la bocina cruza los ejes de los viales (con la cota del vial en el cruce); después se
    /// puede editar con las rutinas de rasantes (<see cref="GradeEdit"/>), por ejemplo añadiendo un acuerdo vertical.
    /// </summary>
    public static class JunctionGrade
    {
        /// <summary>Cota de un vial en un P.K., con aviso si su rasante no lo cubre.</summary>
        static double RoadZ(JunctionRoad r, double pk, string what)
        {
            if (r.Grade == null || r.Grade.Vertices.Count == 0) throw new ArgumentException("El vial " + what + " no tiene rasante.");
            double z = GradeQuery.ElevationAt(r.Grade, pk);
            if (double.IsNaN(z)) throw new ArgumentException("La rasante del vial " + what + " no cubre el P.K. " + pk.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ".");
            return z;
        }

        /// <summary>Puntos de cruce (P.K. de la bocina y P.K. del vial) del eje de la bocina con el eje de un vial, entre dos P.K. del vial; sin repetir y en orden.</summary>
        public static List<double[]> Crossings(PlanAxis bocina, PlanAxis road, double roadPkFrom, double roadPkTo)
        {
            var res = new List<double[]>();
            double step = 0.1, rstep = 0.5;
            var bp = new List<double[]>();
            for (double s = bocina.StartPk; s < bocina.EndPk + 1e-9; s += step) { var p = AxisQuery.PointAt(bocina, Math.Min(s, bocina.EndPk)); bp.Add(new[] { s, p.X, p.Y }); }
            var rp = new List<double[]>();
            double a = Math.Max(roadPkFrom, road.StartPk), b = Math.Min(roadPkTo, road.EndPk);
            for (double s = a; s < b + 1e-9; s += rstep) { var p = AxisQuery.PointAt(road, Math.Min(s, b)); rp.Add(new[] { s, p.X, p.Y }); }
            for (int i = 0; i + 1 < bp.Count; i++)
                for (int j = 0; j + 1 < rp.Count; j++)
                {
                    double t, u;
                    if (!Intersect(bp[i][1], bp[i][2], bp[i + 1][1], bp[i + 1][2], rp[j][1], rp[j][2], rp[j + 1][1], rp[j + 1][2], out t, out u)) continue;
                    double pkB = bp[i][0] + t * (bp[i + 1][0] - bp[i][0]), pkR = rp[j][0] + u * (rp[j + 1][0] - rp[j][0]);
                    if (res.All(r => Math.Abs(r[0] - pkB) > 0.5)) res.Add(new[] { pkB, pkR });
                }
            res.Sort((p, q) => p[0].CompareTo(q[0]));
            return res;
        }

        static bool Intersect(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy, out double t, out double u)
        {
            t = u = 0;
            double rx = bx - ax, ry = by - ay, sx = dx - cx, sy = dy - cy;
            double den = rx * sy - ry * sx;
            if (Math.Abs(den) < 1e-12) return false;
            t = ((cx - ax) * sy - (cy - ay) * sx) / den;
            u = ((cx - ax) * ry - (cy - ay) * rx) / den;
            return t >= 0 && t <= 1 && u >= 0 && u <= 1;
        }

        /// <summary>Rasante por defecto de la bocina.</summary>
        public static GradeLine Build(JunctionGeometry g, JunctionRoad main, JunctionHook hookMain, JunctionRoad secondary, JunctionHook hookSecondary)
        {
            if (g == null || g.Axis == null || g.Axis.Elements.Count == 0) throw new ArgumentException("Falta el eje de la bocina.");
            double len = g.Axis.EndPk - g.Axis.StartPk;
            if (!(len > 0)) throw new ArgumentException("El eje de la bocina no tiene longitud.");
            double z0 = RoadZ(main, hookMain.Pk, "principal"), z1 = RoadZ(secondary, hookSecondary.Pk, "secundario");
            var line = new GradeLine { Name = g.Axis.Name };
            double p0 = g.Axis.StartPk;
            var pts = new SortedDictionary<double, double> { { p0, z0 }, { p0 + len, z1 } };
            // vértices insertados: cruces con los ejes de los viales (la cota es la del vial en el cruce)
            double reach = len + 50;
            foreach (var c in Crossings(g.Axis, main.Axis, hookMain.Pk - reach, hookMain.Pk + reach)) Insert(pts, c[0], RoadZ(main, c[1], "principal"), p0, len);
            foreach (var c in Crossings(g.Axis, secondary.Axis, hookSecondary.Pk - reach, hookSecondary.Pk + reach)) Insert(pts, c[0], RoadZ(secondary, c[1], "secundario"), p0, len);
            // vértice en el P.K. intermedio (en la recta entre sus vecinos) si no hay ya uno cerca
            double mid = p0 + len / 2;
            if (pts.Keys.All(k => Math.Abs(k - mid) > 0.5))
            {
                double lo = pts.Keys.Last(k => k <= mid), hi = pts.Keys.First(k => k > mid);
                pts[mid] = pts[lo] + (pts[hi] - pts[lo]) * (mid - lo) / (hi - lo);
            }
            foreach (var kv in pts) line.Vertices.Add(new GradeVertex(Math.Round(kv.Key, 6), kv.Value));
            return line;
        }

        static void Insert(SortedDictionary<double, double> pts, double pk, double z, double p0, double len)
        {
            if (pk <= p0 + 0.5 || pk >= p0 + len - 0.5) return; // en un extremo ya hay vértice
            if (pts.Keys.Any(k => Math.Abs(k - pk) < 0.5)) return;
            pts[pk] = z;
        }

        /// <summary>Escribe la rasante en <paramref name="path"/> (.RAS) y la incorpora al segmento de la bocina.</summary>
        public static RoadSegment Save(GradeLine grade, string segmentPath, bool overwrite)
        {
            if (grade == null || grade.Vertices.Count < 2) throw new ArgumentException("La rasante necesita al menos dos vértices.");
            string full = Path.GetFullPath(segmentPath);
            string folder = Path.GetDirectoryName(full);
            string name = Path.GetFileNameWithoutExtension(full);
            string ras = Path.Combine(folder, name + ".RAS");
            RasFile.Write(GradeRas.ToDocument(grade), ras, true);
            return JunctionSegment.SetComponent(full, SegmentComponentKind.Rasante, ras);
        }
    }
}
