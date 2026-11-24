using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Anchura de los cortes en planta: la de cada perfil del <c>.TRA</c> o una definida por el usuario [APP §44.4].</summary>
    public enum PlanWidthMode { Automatic, UserDefined }

    /// <summary>Lado del texto del PK respecto al corte.</summary>
    public enum PlanPkSide { Left, Right }

    /// <summary>Opciones del dibujo de los cortes en planta (spec 034b, RF-7); valores por defecto de el programa de referencia [APP §44.4].</summary>
    public class CrossPlanOptions
    {
        public PlanWidthMode Width = PlanWidthMode.Automatic;
        public double Left = 10, Right = 10;
        public bool ShowPk = true, ShowNumber, ShowSlopes;
        public double TextHeight = 1.5;
        public int PkDecimals = 3;
        public PlanPkSide PkSide = PlanPkSide.Left;
        public string Layer = "PERTRAN-TRANS";
        /// <summary>Distancia mínima entre textos de pendiente en el dibujo (0 = sin control) [APP §44.4].</summary>
        public double SlopeOverlap = 0;
        /// <summary>Altura de los textos de pendiente respecto de <see cref="TextHeight"/> (0,4 en el programa de referencia).</summary>
        public double SlopeHeightFactor = 0.4;
    }

    /// <summary>
    /// Cortes de un <c>.TRA</c> dibujados en planta sobre su eje (spec 034b, RF-7) [APP §44.4]: una línea por tramo del perfil, el número y el PK
    /// (alturas 2 × la del texto, girados con el corte) y la pendiente de cada tramo (altura 0,4 × la del texto, girada con el corte).
    /// </summary>
    public static class CrossPlanDraw
    {
        /// <summary>Posición en planta de una distancia al eje (positiva a la derecha) en un PK: <c>P − n·d</c> con <c>n = (−cos az, sen az)</c>.</summary>
        public static XYZ At(AxisPoint ap, double offset)
        {
            double az = AxisMath.GonToRad(ap.Azimuth);
            double nx = -Math.Cos(az), ny = Math.Sin(az);
            return new XYZ(ap.X - nx * offset, ap.Y - ny * offset, 0);
        }

        public static DrawPlan Build(TraDocument doc, PlanAxis axis, CrossPlanOptions o)
        {
            var plan = new DrawPlan();
            double h = o.TextHeight, big = 2 * h, he = o.SlopeHeightFactor * h;
            int number = 0;
            foreach (var p in doc.Profiles)
            {
                number++;
                var pts = p.Points.OrderBy(t => t.Offset).ToList();
                if (pts.Count == 0) continue;
                double pk = Math.Min(Math.Max(p.Pk, axis.StartPk), axis.EndPk);
                var ap = AxisQuery.PointAt(axis, pk);
                double az = AxisMath.GonToRad(ap.Azimuth);
                double rot = (2 * Math.PI - az) % (2 * Math.PI);

                // Tramo dibujado: el del perfil o el limitado por el usuario (con vértices interpolados en los límites)
                var seg = new List<KeyValuePair<double, double>>();
                if (o.Width == PlanWidthMode.UserDefined)
                {
                    double lo = -Math.Abs(o.Left), hi = Math.Abs(o.Right);
                    seg.Add(new KeyValuePair<double, double>(lo, CrossDrawer.ElevationAt(pts, lo)));
                    foreach (var t in pts) if (t.Offset > lo + 1e-9 && t.Offset < hi - 1e-9) seg.Add(new KeyValuePair<double, double>(t.Offset, t.Elevation));
                    seg.Add(new KeyValuePair<double, double>(hi, CrossDrawer.ElevationAt(pts, hi)));
                }
                else foreach (var t in pts) seg.Add(new KeyValuePair<double, double>(t.Offset, t.Elevation));

                double minO = seg[0].Key, maxO = seg[seg.Count - 1].Key;
                double lastTextOffset = double.NegativeInfinity;
                for (int i = 0; i + 1 < seg.Count; i++)
                {
                    double o0 = seg[i].Key, o1 = seg[i + 1].Key;
                    plan.Add(DrawPrim.Line(o.Layer, At(ap, o0), At(ap, o1)));
                    if (!o.ShowSlopes) continue;
                    double dx = o1 - o0, dz = seg[i + 1].Value - seg[i].Value;
                    double slope = Math.Abs(dx) < 1e-9 ? double.PositiveInfinity : Math.Abs(dz / dx * 100);
                    string s = slope > 100 ? "V." : CrossDrawer.F(slope, 1) + "%";
                    double mid = (o0 + o1) / 2;
                    if (o.SlopeOverlap > 0 && mid - lastTextOffset < o.SlopeOverlap) continue;
                    lastTextOffset = mid;
                    // Centrado en el punto medio del tramo, girado con el corte
                    var q = At(ap, mid);
                    plan.Add(DrawPrim.TextAt(o.Layer, s, q, q, he, rot, 1, 0, "Standard", 7));
                }
                if (o.ShowNumber)
                {
                    var q = At(ap, maxO + big);
                    plan.Add(DrawPrim.TextAt(o.Layer, number.ToString(), q, new XYZ(0, 0, 0), big, rot, 0, 0, "Standard", 7));
                }
                if (o.ShowPk)
                {
                    string t = "PK " + CrossDrawer.F(p.Pk, o.PkDecimals);
                    // Ancho estimado del texto: un carácter mide su altura [APP §44.4]
                    var q = o.PkSide == PlanPkSide.Left ? At(ap, minO - t.Length * big) : At(ap, maxO + big * (o.ShowNumber ? 2 : 1));
                    plan.Add(DrawPrim.TextAt(o.Layer, t, q, new XYZ(0, 0, 0), big, rot, 0, 0, "Standard", 7));
                }
            }
            return plan;
        }
    }
}
