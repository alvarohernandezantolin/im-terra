using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Primitivas de la matriz de perfiles de un <c>.TRA</c> (spec 034b, RF-2 a RF-5). Las constantes de posición salen de los volcados de el programa de referencia
    /// (<c>Funciones_probadas.md</c> §44) con altura de texto 1,5, celda de 70 y escalas 1:1000; los desplazamientos que dependen de la altura de texto se
    /// expresan en múltiplos de ella.
    /// </summary>
    public static class CrossDrawer
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Distancia del eje (cota del eje) al borde superior de la celda [APP §44.1].</summary>
        public const double AxisBelowTop = 30.5;
        /// <summary>Semialtura de la línea de eje [APP §44.1].</summary>
        public const double AxisHalf = 8.75;
        /// <summary>Del borde superior de la celda a la primera fila de la guitarra [APP §44.1].</summary>
        public const double GuitarTop = 43.819;
        /// <summary>Del borde superior al texto «P.K.= … - Perfil nº …» [APP §44.1].</summary>
        public const double PkTextBelowTop = 27.681;

        /// <summary>«%.nf» de C: conserva el signo de los valores negativos que redondean a cero («-0.000») [APP §44.1].</summary>
        public static string F(double v, int d)
        {
            bool neg = v < 0 || (v == 0 && double.IsNegativeInfinity(1.0 / v));
            string s = Math.Abs(v).ToString("F" + d, Inv);
            return neg ? "-" + s : s;
        }

        /// <summary>Capa con prefijo: <c>PERTRAN-TERRENO</c>.</summary>
        public static string Layer(CrossDrawOptions o, string suffix)
        {
            return (string.IsNullOrWhiteSpace(o.LayerPrefix) ? "PERTRAN" : o.LayerPrefix.Trim()) + "-" + suffix;
        }

        /// <summary>Cota del perfil en la distancia 0 (interpolada; la del extremo más cercano si no la cruza).</summary>
        public static double AxisElevation(TraProfile p)
        {
            var pts = p.Points.OrderBy(t => t.Offset).ToList();
            if (pts.Count == 0) return 0;
            return ElevationAt(pts, 0);
        }

        /// <summary>Cota en una distancia por interpolación lineal (la del extremo más cercano fuera del perfil).</summary>
        public static double ElevationAt(List<TraPoint> pts, double offset)
        {
            if (pts.Count == 0) return 0;
            for (int i = 0; i < pts.Count; i++) if (Math.Abs(pts[i].Offset - offset) < 1e-9) return pts[i].Elevation;
            if (offset <= pts[0].Offset) return pts[0].Elevation;
            if (offset >= pts[pts.Count - 1].Offset) return pts[pts.Count - 1].Elevation;
            for (int i = 0; i + 1 < pts.Count; i++)
                if (pts[i].Offset <= offset && pts[i + 1].Offset >= offset)
                {
                    double dx = pts[i + 1].Offset - pts[i].Offset;
                    return dx < 1e-12 ? pts[i].Elevation : pts[i].Elevation + (pts[i + 1].Elevation - pts[i].Elevation) * (offset - pts[i].Offset) / dx;
                }
            return pts[0].Elevation;
        }

        /// <summary>Plan de primitivas de toda la matriz. <paramref name="title"/> vacío: el de las opciones o «Perfiles».</summary>
        public static DrawPlan Build(TraDocument doc, CrossDrawOptions o, XYZ origin, string title)
        {
            var L = CrossLayout.Build(doc, o, origin);
            var plan = new DrawPlan();
            double h = o.TextHeight;
            string lTxt = Layer(o, "TEXTO"), lTer = Layer(o, "TERRENO"), lEje = Layer(o, "EJE"), lGui = Layer(o, "GUITARRA"), lGuiN = Layer(o, "GUITARRA_N");
            string style = string.IsNullOrWhiteSpace(o.TextStyle) ? "Standard" : o.TextStyle;
            double k = o.VScale > 0 ? o.HScale / o.VScale : 1;

            // Título general y escala, arriba a la izquierda [APP §44.1]
            plan.Add(DrawPrim.TextAt(lTxt, "ESCALA 1:" + o.HScale.ToString("0.##", Inv), new XYZ(origin.X, origin.Y, 0), new XYZ(origin.X, origin.Y, 0), h, 0, 2, 0, style, 7));
            plan.Add(DrawPrim.TextAt(lTxt, !string.IsNullOrWhiteSpace(title) ? title : (string.IsNullOrWhiteSpace(o.Title) ? "Perfiles" : o.Title),
                new XYZ(origin.X, origin.Y + 3 * h, 0), new XYZ(origin.X, origin.Y + 3 * h, 0), 2 * h, 0, 2, 0, style, 7));
            plan.Add(DrawPrim.PointAt(lTxt, new XYZ(origin.X, origin.Y, 0)));
            plan.Add(DrawPrim.PointAt(lTxt, new XYZ(origin.X, origin.Y + 3 * h, 0)));
            if (o.Guitar)
                plan.Add(DrawPrim.TextAt(lGui, "", new XYZ(origin.X + 0.55, origin.Y + 9 * h, 0), new XYZ(0, 0, 0), h, 0, 0, 0, style, 7));

            foreach (var c in L.Cells)
            {
                var p = c.Profile;
                var pts = p.Points.OrderBy(t => t.Offset).ToList();
                if (pts.Count == 0) continue;
                double zE = ElevationAt(pts, 0);
                double yE = c.Top - AxisBelowTop;
                Func<double, double> Y = z => yE + (z - zE) * k;

                // Terreno y eje
                plan.Add(DrawPrim.Polyline(lTer, pts.Select(t => new XYZ(c.AxisX + t.Offset, Y(t.Elevation), 0))));
                plan.Add(DrawPrim.Line(lEje, new XYZ(c.AxisX, yE - AxisHalf, 0), new XYZ(c.AxisX, yE + AxisHalf, 0)));

                // Texto del perfil: P.K. y número
                string head = "";
                if (o.ShowPk) head = o.PkPrefix + "  " + F(p.Pk, o.TextDecimals);
                if (o.ShowProfileNumber) head = head.Length > 0 ? head + " - " + o.ProfileNumberPrefix + c.Number : o.ProfileNumberPrefix + c.Number;
                if (head.Length > 0)
                    plan.Add(DrawPrim.TextAt(lTxt, head, new XYZ(c.AxisX, c.Top - PkTextBelowTop, 0), new XYZ(c.AxisX, c.Top - PkTextBelowTop, 0), 2 * h, 0, 1, 0, style, 7));

                // Cota del eje («Zt=»), como elemento de la guitarra [APP §44.7]
                if (o.ShowTerrainElevation)
                    plan.Add(DrawPrim.TextAt(lGuiN, o.TerrainPrefix + F(zE, o.TextDecimals), new XYZ(c.AxisX - 7.3036, c.Top - 29.181, 0), new XYZ(c.AxisX - 7.3036, c.Top - 29.181, 0), h, 0, 2, 1, style, 7));

                // Marcas de los vértices
                var marks = MarkOffsets(pts, o);
                foreach (double m in marks)
                {
                    double yz = Y(ElevationAt(pts, m));
                    plan.Add(DrawPrim.Line(lGuiN, new XYZ(c.AxisX + m, yz + h / 2, 0), new XYZ(c.AxisX + m, yz - h / 2, 0)));
                }
                // Tres marcas más: eje, último y primero (llevan la cota Zt) [APP §44.7]
                double yAx = Y(zE);
                plan.Add(DrawPrim.Line(lGuiN, new XYZ(c.AxisX, yAx + h / 2, 0), new XYZ(c.AxisX, yAx - h / 2, 0)));
                var last = pts[pts.Count - 1]; var first = pts[0];
                plan.Add(DrawPrim.Line(lGuiN, new XYZ(c.AxisX + last.Offset, Y(last.Elevation) - h / 2, 0), new XYZ(c.AxisX + last.Offset, Y(last.Elevation) + h / 2, 0)));
                plan.Add(DrawPrim.Line(lGuiN, new XYZ(c.AxisX + first.Offset, Y(first.Elevation) - h / 2, 0), new XYZ(c.AxisX + first.Offset, Y(first.Elevation) + h / 2, 0)));

                if (o.Guitar) AddGuitar(plan, o, c, pts, marks, lGui, style, h);
            }
            return plan;
        }

        /// <summary>Distancias de las marcas: una por vértice o, a intervalo, extremos, eje y múltiplos del intervalo [APP §44.1, §44.7].</summary>
        public static List<double> MarkOffsets(List<TraPoint> pts, CrossDrawOptions o)
        {
            if (o.Marks == GuitarMarks.PerVertex || o.MarkInterval <= 0) return pts.Select(t => t.Offset).ToList();
            double lo = pts[0].Offset, hi = pts[pts.Count - 1].Offset;
            // El eje se marca en el vértice más cercano a 0 si está a menos de 1,5 mm (puede ser «-0.000»)
            double axis = pts.OrderBy(t => Math.Abs(t.Offset)).First().Offset;
            var set = new List<double> { lo, Math.Abs(axis) < 0.0015 ? axis : 0, hi };
            for (double d = o.MarkInterval; d < hi; d += o.MarkInterval) set.Add(d);
            for (double d = -o.MarkInterval; d > lo; d -= o.MarkInterval) set.Add(d);
            return set.Where(x => x >= lo - 1e-9 && x <= hi + 1e-9).Distinct().OrderBy(x => x).ToList();
        }

        static void AddGuitar(DrawPlan plan, CrossDrawOptions o, CrossCell c, List<TraPoint> pts, List<double> marks, string lGui, string style, double h)
        {
            var rows = new List<string>();
            if (o.GuitarDistances) rows.Add("Distancias");
            if (o.GuitarElevations) rows.Add("Cota Terreno");
            if (o.GuitarCodes) rows.Add("Códigos");
            double pitch = o.ElementInterval + 4;
            double tick = 0.08 * h, textUp = 0.16 * h;
            for (int r = 0; r < rows.Count; r++)
            {
                double y = c.Top - GuitarTop - r * pitch;
                double x0 = c.AxisX + pts[0].Offset, x1 = c.AxisX + pts[pts.Count - 1].Offset;
                plan.Add(DrawPrim.Line(lGui, new XYZ(x0, y, 0), new XYZ(x1, y, 0)));
                foreach (double m in marks)
                {
                    double x = c.AxisX + m;
                    plan.Add(DrawPrim.Line(lGui, new XYZ(x, y - tick, 0), new XYZ(x, y + tick, 0)));
                    string s;
                    if (rows[r] == "Distancias") s = F(m, o.TextDecimals);
                    else if (rows[r] == "Cota Terreno") s = F(ElevationAt(pts, m), o.TextDecimals);
                    else s = CodeAt(pts, m);
                    plan.Add(DrawPrim.TextAt(lGui, s, new XYZ(x + h / 2, y + textUp, 0), new XYZ(x, y + textUp, 0), h, Math.PI / 2, 0, 2, style, 7));
                }
                plan.Add(DrawPrim.TextAt(lGui, rows[r], new XYZ(x0 - 15 - 7, y + 2 * h, 0), new XYZ(x0 - 15, y + 2 * h, 0), h, 0, 2, 2, style, 7));
            }
        }

        static string CodeAt(List<TraPoint> pts, double offset)
        {
            var t = pts.FirstOrDefault(q => Math.Abs(q.Offset - offset) < 1e-9);
            if (t == null) t = pts.OrderBy(q => Math.Abs(q.Offset - offset)).First();
            return t.Layer ?? "";
        }
    }
}
