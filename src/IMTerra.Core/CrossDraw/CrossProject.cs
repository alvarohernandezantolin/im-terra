using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Un perfil de una matriz ya dibujada: dónde está su eje y cómo se pasa de (distancia, cota) a coordenadas del dibujo.</summary>
    public sealed class DrawnProfile
    {
        public int Number;
        public double Pk;
        /// <summary>X del eje del perfil en el dibujo.</summary>
        public double AxisX;
        /// <summary>Y del punto del eje y su cota (el resto de cotas se miden desde ahí).</summary>
        public double AxisY, AxisZ;
        /// <summary>Exageración vertical (escala horizontal / escala vertical).</summary>
        public double Scale = 1;
        /// <summary>Distancias mínima y máxima dibujadas (anchura del perfil).</summary>
        public double MinOffset, MaxOffset;

        public double XOf(double offset) { return AxisX + offset; }
        public double YOf(double z) { return AxisY + (z - AxisZ) * Scale; }
        public double OffsetOf(double x) { return x - AxisX; }
        public double ZOf(double y) { return AxisZ + (y - AxisY) / (Scale == 0 ? 1 : Scale); }
    }

    /// <summary>Un punto del dibujo proyectado sobre un perfil.</summary>
    public sealed class ProjectionHit
    {
        public int Profile;     // número del perfil dentro de la matriz (1…)
        public double Pk, Offset, Z, X, Y;
        public string Number = "", Code = "";
    }

    /// <summary>Un punto que se quiere proyectar (del modelo del terreno o coordenadas del dibujo).</summary>
    public sealed class ProjectablePoint
    {
        public string Number = "", Code = "";
        public double X, Y, Z;
        public bool HasZ = true;
    }

    /// <summary>Opciones de la proyección de puntos [REF §3.29].</summary>
    public class ProjectPointsOptions
    {
        public double PkTolerance = 0.05, MaxDistance = 20;
        public bool Label, ShowNumber = true, ShowOffset = true, ShowElevation = true, ShowCode;
        public double TextHeight = 1.5;
        public int Decimals = 3;
        /// <summary>Vacío = marca (círculo); con nombre, una inserción de ese bloque.</summary>
        public string Block = "";
        public string Layer = "PERTRAN-PUNTOS";
    }

    /// <summary>Opciones de «Rotular distancia y cota» [REF §3.31].</summary>
    public class AnnotateOptions
    {
        public bool Vertical;
        public bool Distance = true, Elevation = true;
        public string DistancePrefix = "D:", ElevationPrefix = "Cota:";
        public double TextHeight = 1.5;
        public int Decimals = 3;
        public string Layer = "PERTRAN-TEXTO";
    }

    /// <summary>
    /// Proyección de polilíneas 3D y puntos sobre perfiles dibujados y rotulado (spec 034b, RF-8 a RF-10) [APP §44.6, REF §3.28-§3.31].
    /// </summary>
    public static class CrossProject
    {
        /// <summary>Los perfiles de una disposición con sus ejes en el dibujo (cota del eje desde las posiciones de <see cref="CrossDrawer"/>).</summary>
        public static List<DrawnProfile> Drawn(CrossLayoutInfo L, CrossDrawOptions o)
        {
            var res = new List<DrawnProfile>();
            double k = o.VScale > 0 ? o.HScale / o.VScale : 1;
            foreach (var c in L.Cells)
            {
                var pts = c.Profile.Points.OrderBy(t => t.Offset).ToList();
                if (pts.Count == 0) continue;
                res.Add(new DrawnProfile
                {
                    Number = c.Number, Pk = c.Profile.Pk, AxisX = c.AxisX, AxisY = c.Top - CrossDrawer.AxisBelowTop,
                    AxisZ = CrossDrawer.ElevationAt(pts, 0), Scale = k, MinOffset = pts[0].Offset, MaxOffset = pts[pts.Count - 1].Offset
                });
            }
            return res;
        }

        /// <summary>Cruces de la perpendicular al eje de cada perfil con las polilíneas (en planta): distancia y cota (interpolada en la polilínea) y posición en el dibujo.</summary>
        public static List<ProjectionHit> Polylines(PlanAxis axis, IList<DrawnProfile> profiles, IList<IList<XYZ>> polylines)
        {
            if (polylines == null || polylines.Count == 0) throw new ArgumentException("Indique al menos una polilínea.");
            var res = new List<ProjectionHit>();
            foreach (var p in profiles)
            {
                double pk = Math.Min(Math.Max(p.Pk, axis.StartPk), axis.EndPk);
                var ap = AxisQuery.PointAt(axis, pk);
                double az = AxisMath.GonToRad(ap.Azimuth), nx = -Math.Cos(az), ny = Math.Sin(az);
                double ax = ap.X - nx * p.MinOffset, ay = ap.Y - ny * p.MinOffset, bx = ap.X - nx * p.MaxOffset, by = ap.Y - ny * p.MaxOffset;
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
                        double off = p.MinOffset + t * (p.MaxOffset - p.MinOffset);
                        double z = poly[j].Z + u * (poly[j + 1].Z - poly[j].Z);
                        res.Add(new ProjectionHit { Profile = p.Number, Pk = p.Pk, Offset = off, Z = z, X = p.XOf(off), Y = p.YOf(z) });
                    }
            }
            return res;
        }

        /// <summary>
        /// Proyecta puntos: pie en el eje → PK; se busca el perfil con ese PK dentro de la tolerancia y se admite el punto si está a menos de la distancia máxima
        /// del eje. Devuelve los proyectados y avisa de los que no [REF §3.29, MSG 14,34].
        /// </summary>
        public static List<ProjectionHit> Points(PlanAxis axis, IList<DrawnProfile> profiles, IList<ProjectablePoint> points, ProjectPointsOptions o, out List<string> warnings)
        {
            var res = new List<ProjectionHit>(); warnings = new List<string>();
            foreach (var q in points)
            {
                string who = string.IsNullOrEmpty(q.Number) ? q.X.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "," + q.Y.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) : q.Number;
                if (!q.HasZ) { warnings.Add("El punto «" + who + "» no tiene cota."); continue; }
                var ap = AxisQuery.Project(axis, q.X, q.Y);
                if (Math.Abs(ap.Offset) > o.MaxDistance) { warnings.Add("El punto «" + who + "» está a " + Math.Abs(ap.Offset).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " m del eje (máximo " + o.MaxDistance.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ")."); continue; }
                DrawnProfile best = null; double bd = double.MaxValue;
                foreach (var p in profiles) { double d = Math.Abs(p.Pk - ap.Pk); if (d < bd) { bd = d; best = p; } }
                if (best == null || bd > o.PkTolerance) { warnings.Add("El punto «" + who + "» no proyecta en los transversales (PK " + ap.Pk.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ")."); continue; }
                res.Add(new ProjectionHit { Profile = best.Number, Pk = best.Pk, Offset = ap.Offset, Z = q.Z, X = best.XOf(ap.Offset), Y = best.YOf(q.Z), Number = q.Number, Code = q.Code });
            }
            return res;
        }

        /// <summary>Primitivas de los puntos proyectados: marca (círculo) o bloque y, si se pide, los rótulos [REF §3.29].</summary>
        public static DrawPlan PointMarks(IList<ProjectionHit> hits, ProjectPointsOptions o)
        {
            var plan = new DrawPlan();
            double h = o.TextHeight;
            foreach (var hit in hits)
            {
                if (!string.IsNullOrWhiteSpace(o.Block)) plan.Add(DrawPrim.InsertAt(o.Layer, o.Block, new XYZ(hit.X, hit.Y, 0)));
                else plan.Add(DrawPrim.CircleAt(o.Layer, new XYZ(hit.X, hit.Y, 0), h / 3));
                if (!o.Label) continue;
                var lines = new List<string>();
                if (o.ShowNumber && hit.Number.Length > 0) lines.Add(hit.Number);
                if (o.ShowOffset) lines.Add(CrossDrawer.F(hit.Offset, o.Decimals));
                if (o.ShowElevation) lines.Add(CrossDrawer.F(hit.Z, o.Decimals));
                if (o.ShowCode && hit.Code.Length > 0) lines.Add(hit.Code);
                for (int i = 0; i < lines.Count; i++)
                {
                    var at = new XYZ(hit.X + h / 2, hit.Y - i * h * 1.2, 0);
                    plan.Add(DrawPrim.TextAt(o.Layer, lines[i], at, at, h, 0, 0, 0, "Standard", 7));
                }
            }
            return plan;
        }

        /// <summary>Distancia al eje y cota del punto designado en un perfil dibujado, rotuladas junto a él [REF §3.31].</summary>
        public static DrawPlan Annotate(DrawnProfile p, XYZ pick, AnnotateOptions o)
        {
            var plan = new DrawPlan();
            double d = p.OffsetOf(pick.X), z = p.ZOf(pick.Y);
            double rot = o.Vertical ? Math.PI / 2 : 0;
            double step = o.TextHeight * 1.5;
            int i = 0;
            if (o.Distance) { plan.Add(DrawPrim.TextAt(o.Layer, o.DistancePrefix + CrossDrawer.F(d, o.Decimals), Place(pick, o, i++, step), Place(pick, o, i - 1, step), o.TextHeight, rot, 0, 0, "Standard", 7)); }
            if (o.Elevation) { plan.Add(DrawPrim.TextAt(o.Layer, o.ElevationPrefix + CrossDrawer.F(z, o.Decimals), Place(pick, o, i++, step), Place(pick, o, i - 1, step), o.TextHeight, rot, 0, 0, "Standard", 7)); }
            return plan;
        }

        static XYZ Place(XYZ pick, AnnotateOptions o, int i, double step)
        {
            return o.Vertical ? new XYZ(pick.X + i * step, pick.Y, 0) : new XYZ(pick.X, pick.Y - i * step, 0);
        }
    }
}
