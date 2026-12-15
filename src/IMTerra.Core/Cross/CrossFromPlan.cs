using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Perfiles dibujados en planta → transversales (spec 034c, RF-5; Funciones_probadas §45.7). Cada línea es un corte: el PK es el de su cruce con el
    /// eje (redondeado a <c>RoundStep</c>), las distancias se miden a lo largo de la línea desde ese cruce (negativas a la izquierda del eje) y los
    /// vértices son los de la superficie sobre la línea (código <see cref="RefProgram.Code"/>), sin vértice de eje añadido (opcional). El resultado va ordenado por PK; una segunda
    /// línea en un PK ya usado se ignora.
    /// </summary>
    public static class CrossFromPlan
    {
        const double Eps = 1e-9;

        public static TraDocument Convert(PlanAxis axis, ISurface surface, IList<PlanCut> cuts, PlanConvOptions o)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (surface == null) throw new ArgumentException("No existe superficie activa.");
            if (cuts == null || cuts.Count == 0) throw new ArgumentException("No hay líneas de corte.");
            var list = new List<TraProfile>();
            foreach (var c in cuts)
            {
                var p = One(axis, surface, c, o);
                if (p == null) continue;
                if (list.Any(q => Math.Abs(q.Pk - p.Pk) < 1e-6)) continue;
                list.Add(p);
            }
            if (list.Count == 0) throw new ArgumentException("Ninguna línea cruza el eje sobre la superficie.");
            list.Sort((a, b) => a.Pk.CompareTo(b.Pk));
            var doc = new TraDocument();
            doc.Profiles.AddRange(list);
            return doc;
        }

        /// <summary>El corte de una línea, o null si no cruza el eje o no toca la superficie.</summary>
        public static TraProfile One(PlanAxis axis, ISurface surface, PlanCut c, PlanConvOptions o)
        {
            double len = Math.Sqrt((c.X2 - c.X1) * (c.X2 - c.X1) + (c.Y2 - c.Y1) * (c.Y2 - c.Y1));
            if (len < Eps) return null;
            double x1 = c.X1, y1 = c.Y1, x2 = c.X2, y2 = c.Y2;
            double o1 = AxisQuery.Project(axis, x1, y1).Offset, o2 = AxisQuery.Project(axis, x2, y2).Offset;
            if ((o1 < 0) == (o2 < 0) && Math.Abs(o1) > 1e-9 && Math.Abs(o2) > 1e-9) return null; // no cruza el eje
            if (o1 > o2) { double t; t = x1; x1 = x2; x2 = t; t = y1; y1 = y2; y2 = t; t = o1; o1 = o2; o2 = t; } // de izquierda (negativo) a derecha
            // cruce con el eje: bisección sobre el desplazamiento con signo
            double lo = 0, hi = 1;
            for (int i = 0; i < 80; i++)
            {
                double m = (lo + hi) / 2;
                double om = AxisQuery.Project(axis, x1 + (x2 - x1) * m, y1 + (y2 - y1) * m).Offset;
                if (om < 0) lo = m; else hi = m;
            }
            double tc = (lo + hi) / 2;
            double cx = x1 + (x2 - x1) * tc, cy = y1 + (y2 - y1) * tc;
            var ap = AxisQuery.Project(axis, cx, cy);
            double pk = ap.Pk;
            if (o.RoundPk && o.RoundStep > 0) pk = Math.Round(pk / o.RoundStep, MidpointRounding.AwayFromZero) * o.RoundStep;
            double crossDist = tc * len;
            var line = new Alignment(new[] { new XYZ(x1, y1, 0), new XYZ(x2, y2, 0) });
            var list = new List<TraPoint>();
            foreach (var p in line.Sample(surface, 0, true))
            {
                if (double.IsNaN(p.Z) || double.IsInfinity(p.Z)) continue;
                list.Add(new TraPoint { Offset = p.Dist - crossDist, Elevation = p.Z, Layer = o.Code });
            }
            for (int i = 1; i < list.Count; ) { if (list[i].Offset - list[i - 1].Offset < CrossGenerate.MergeTolerance) list.RemoveAt(i); else i++; }
            if (list.Count == 0) return null;
            if (o.AxisVertex && !list.Any(t => Math.Abs(t.Offset) < CrossGenerate.AxisTolerance))
            {
                double z;
                if (surface.TryGetZ(cx, cy, out z) && !double.IsNaN(z))
                {
                    list.Add(new TraPoint { Offset = 0, Elevation = z, Layer = o.Code });
                    list.Sort((a, b) => a.Offset.CompareTo(b.Offset));
                }
            }
            if (o.Skewed && !string.IsNullOrEmpty(o.SkewCode))
            {
                double az = AxisMath.GonToRad(ap.Azimuth);
                double ang = Math.Abs(Skew(az, x2 - x1, y2 - y1)) * 180 / Math.PI;
                if (ang > o.SkewTolerance) foreach (var t in list) t.Layer = o.SkewCode;
            }
            var prof = new TraProfile { Pk = pk };
            prof.Points.AddRange(list);
            return prof;
        }

        /// <summary>Ángulo (rad) entre la línea y la normal al eje.</summary>
        public static double Skew(double azimuthRad, double dx, double dy)
        {
            double nx = Math.Cos(azimuthRad), ny = -Math.Sin(azimuthRad); // normal hacia la derecha
            double l = Math.Sqrt(dx * dx + dy * dy);
            double cos = Math.Abs((dx * nx + dy * ny) / l);
            return Math.Acos(Math.Min(1, cos));
        }
    }
}
