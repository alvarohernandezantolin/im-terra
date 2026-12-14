using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vistas previas de la spec 050. Los dibujos usan el mismo núcleo que las órdenes, para que enseñen lo que va a salir.

        static readonly Color BreakGone = Color.FromArgb(255, 110, 90);
        static readonly Color BreakStays = Color.FromArgb(110, 210, 150);
        static readonly Color BreakPoint = Color.FromArgb(150, 165, 180);

        /// <summary>Pasa de coordenadas de la muestra (0..1) a la pantalla.</summary>
        static Func<double, double, PointF> SampleArea(Rectangle r, out RectangleF area)
        {
            var a = new RectangleF(r.Left + 24, r.Top + 24, r.Width - 48, Math.Max(100, r.Height - 48));
            area = a;
            return (x, y) => new PointF(a.Left + (float)x * a.Width, a.Bottom - (float)y * a.Height);
        }

        static void SamplePoint(Graphics g, PointF p, string text, Color c)
        {
            using (var pen = new Pen(c, 1.4f)) { g.DrawLine(pen, p.X - 4, p.Y, p.X + 4, p.Y); g.DrawLine(pen, p.X, p.Y - 4, p.X, p.Y + 4); }
            if (!string.IsNullOrEmpty(text)) Tag(g, p.X + 2, p.Y - 11, text, c);
        }

        static void BreakLinePreview(Graphics g, Rectangle r, BreakLineOptions o)
        {
            Prepare(g, r);
            var p = SampleArea(r, out var area);
            var color = LayerColor(o.Layer, CadColor(o.Color));
            // dos puntos y, en «Punto más cercano», un arco por tres puntos dividido con la flecha elegida (en la muestra, 100 m de ancho)
            var nearest = o as BreakNearestOptions;
            var line = new List<XYZ> { new XYZ(6, 15, 0), new XYZ(30, 30, 0) };
            var arc = nearest != null
                ? ThreePointArc.Build(new XYZ(30, 30, 0), new XYZ(60, 70, 0), new XYZ(92, 30, 0), Math.Max(0.001, nearest.ArcSag) * 20)
                : new List<XYZ> { new XYZ(30, 30, 0), new XYZ(60, 70, 0), new XYZ(92, 30, 0) };
            line.AddRange(arc.Skip(1));
            using (var pen = new Pen(color, 2.2f)) g.DrawLines(pen, line.Select(v => p(v.X / 100, v.Y / 100)).ToArray());
            using (var b = new SolidBrush(color)) foreach (var v in arc) { var q = p(v.X / 100, v.Y / 100); g.FillEllipse(b, q.X - 2, q.Y - 2, 4, 4); }
            SamplePoint(g, p(0.06, 0.15), "101", BreakPoint);
            SamplePoint(g, p(0.30, 0.30), "102", BreakPoint);
            SamplePoint(g, p(0.60, 0.70), nearest != null ? "103 (paso)" : "103", BreakPoint);
            SamplePoint(g, p(0.92, 0.30), "104", BreakPoint);
            SamplePoint(g, p(0.65, 0.2), "otro punto", BreakPoint);
            Info(g, r, true,
                "Capa «" + (o.Layer ?? "").Trim() + "»; si es nueva, color " + o.Color + " y " + (o.Linetype ?? "").Trim(),
                "Polilínea 3D con las cotas de los puntos",
                nearest != null ? "Los arcos se dividen con flecha de " + nearest.ArcSag.ToString("0.###", CultureInfo.InvariantCulture) + " m" : "Une los puntos en el orden en que se den");
        }

        /// <summary>El color ACI como lo da el CAD.</summary>
        static Color CadColor(int aci) { return Readable(IMTerra.Cad.CadUtil.AciColor((short)Math.Max(1, Math.Min(255, aci)))); }

        static void CodeBreakPreview(Graphics g, Rectangle r, CodeBreakOptions o)
        {
            Prepare(g, r);
            var p = SampleArea(r, out var area);
            string code = string.IsNullOrWhiteSpace(o.Code) ? "BORDE" : o.Code.Trim();
            var color = LayerColor(string.IsNullOrWhiteSpace(o.Layer) ? code : o.Layer, CadColor(o.Color));
            var sample = new[]
            {
                Tuple.Create("1", " I", 0.06, 0.70), Tuple.Create("2", "", 0.28, 0.82), Tuple.Create("3", "", 0.52, 0.72), Tuple.Create("5", " F", 0.80, 0.84),
                Tuple.Create("11", " I", 0.12, 0.20), Tuple.Create("12", "", 0.45, 0.38), Tuple.Create("13", "", 0.70, 0.18), Tuple.Create("14", " C", 0.40, 0.08)
            };
            var records = sample.Select(s => new PointRecord { Name = s.Item1, Code = code + s.Item2, X = s.Item3, Y = s.Item4, Z = 0 }).ToList();
            var result = CodeBreaklines.Build(records, code, o.Consecutive);
            using (var pen = new Pen(color, 2.2f))
                foreach (var l in result.Lines)
                {
                    var pts = l.Points.Select(q => p(q.X, q.Y)).ToList();
                    if (l.Closed) pts.Add(pts[0]);
                    g.DrawLines(pen, pts.ToArray());
                }
            foreach (var s in sample) SamplePoint(g, p(s.Item3, s.Item4), s.Item1 + " " + code + s.Item2, BreakPoint);
            Info(g, r, true,
                "«I» empieza, «F» termina, «C» cierra",
                o.Consecutive ? "Solo consecutivos: se parte entre el 3 y el 5" : "Se unen en orden de número",
                "Capa: " + (string.IsNullOrWhiteSpace(o.Layer) ? "la del código (" + code + ")" : o.Layer.Trim()) + "; color " + o.Color + " y " + (o.Linetype ?? "").Trim() + " si es nueva");
        }

        static void BreakParallelPreview(Graphics g, Rectangle r, BreakParallelOptions o)
        {
            Prepare(g, r);
            var p = SampleArea(r, out var area);
            var line = new List<XYZ> { new XYZ(10, 10, 100), new XYZ(10, 50, 101), new XYZ(45, 75, 102), new XYZ(90, 75, 102.5) };
            var options = new ParallelOptions
            {
                Left = false, StartSeparation = 14, EndSeparation = 14, Heights = (ParallelHeights)(int)o.Heights,
                Value = o.Heights == CotasParalela.Desplazar ? o.Increment : o.Heights == CotasParalela.Constante ? o.Elevation : o.Slope,
                Codes = new[] { "15", "15", "-10", "-10" }
            };
            var result = ParallelLine.Build(line, false, options);
            var color = LayerColor(o.Layer, CadColor(o.Color));
            Func<XYZ, PointF> at = v => p(v.X / 100, v.Y / 100);
            using (var pen = new Pen(BreakStays, 1.8f)) g.DrawLines(pen, line.Select(at).ToArray());
            using (var pen = new Pen(color, 2.4f)) g.DrawLines(pen, result.Points.Select(at).ToArray());
            var inv = CultureInfo.InvariantCulture;
            for (int i = 0; i < line.Count; i++) Tag(g, at(line[i]).X - 14, at(line[i]).Y - 9, line[i].Z.ToString("0.00", inv), BreakStays);
            for (int i = 0; i < result.Points.Count; i++)
            {
                var q = at(result.Points[i]);
                if (o.CreatePoints) SamplePoint(g, q, null, color);
                string z = o.Heights == CotasParalela.Manual ? "z = ?" : result.Points[i].Z.ToString("0.00", inv);
                Tag(g, q.X + 16, q.Y + 10, z, color);
            }
            string heights;
            switch (o.Heights)
            {
                case CotasParalela.Desplazar: heights = "Cotas de la base más " + o.Increment.ToString("0.###", inv) + " m"; break;
                case CotasParalela.Constante: heights = "Todo a la cota " + o.Elevation.ToString("0.###", inv); break;
                case CotasParalela.Pendiente: heights = "Base más " + o.Slope.ToString("0.###", inv) + " % de la separación (aquí 14 m)"; break;
                case CotasParalela.Manual: heights = "Las cotas se piden vértice a vértice"; break;
                case CotasParalela.Codigos: heights = "Base más los centímetros del código (aquí 15 y −10)"; break;
                default: heights = "Las mismas cotas que la base"; break;
            }
            Info(g, r, false,
                o.Source == OrigenParalela.Puntos ? "La base se dibuja antes indicando puntos" : "La base es una polilínea que se designa",
                heights,
                "Capa «" + (o.Layer ?? "").Trim() + "»; color " + o.Color + " si es nueva",
                o.CreatePoints ? "Con puntos: nivel " + Levels.Name((int)o.Level).Replace('_', ' ') + ", código «" + (o.PointCode ?? "").Trim() + "»" : "Sin puntos nuevos");
        }

        static string LayersText(string layers)
        {
            var list = LayerListEditor.SplitLayers(layers);
            return list.Count == 0 ? "Las polilíneas se designan en el dibujo" : "Capas: " + string.Join(", ", list.Take(3)) + (list.Count > 3 ? " y " + (list.Count - 3) + " más" : "");
        }

        static void BreakTo2DPreview(Graphics g, Rectangle r, BreakTo2DOptions o)
        {
            Prepare(g, r);
            var p = SampleArea(r, out var area);
            var on = new[] { p(0.08, 0.70), p(0.35, 0.82), p(0.62, 0.68), p(0.90, 0.80) };
            var off = new[] { p(0.08, 0.20), p(0.40, 0.34), p(0.66, 0.16), p(0.90, 0.30) };
            using (var pen = new Pen(BreakGone, 2f)) g.DrawLines(pen, on);
            using (var pen = new Pen(o.OnlyOnPoints ? BreakStays : BreakGone, 2f)) g.DrawLines(pen, off);
            foreach (var q in on) SamplePoint(g, q, null, BreakPoint);
            SamplePoint(g, off[0], null, BreakPoint);
            Tag(g, on[1].X + 40, on[1].Y + 26, "pasa por puntos: a 2D, cota 0", BreakGone);
            Tag(g, off[1].X + 40, off[1].Y - 24, o.OnlyOnPoints ? "con vértices sin punto: se queda en 3D" : "también pasa a 2D, cota 0", o.OnlyOnPoints ? BreakStays : BreakGone);
            Info(g, r, true, LayersText(o.Layers), "Las cotas de las que se convierten se quitan");
        }

        static void BreakTo3DPreview(Graphics g, Rectangle r, BreakTo3DOptions o)
        {
            Prepare(g, r);
            var p = SampleArea(r, out var area);
            // planta: dos vértices sobre puntos, uno dentro de la superficie y otro fuera de todo
            var line = new List<XYZ> { new XYZ(8, 45, 0), new XYZ(34, 62, 0), new XYZ(62, 48, 0), new XYZ(92, 66, 0) };
            var points = new PointIndex(new[] { new PointRecord { Name = "1", X = 8, Y = 45, Z = 100 }, new PointRecord { Name = "2", X = 34, Y = 62, Z = 101 } }, 0.001);
            SurfaceZ surface = delegate (double x, double y, out double z) { z = 102.4; return x < 75; };
            var heights = ElevationAssign.Assign(line, false, o.UsePoints ? points : null, o.UseSurface ? surface : null, o.Interpolate);
            using (var fill = new SolidBrush(Color.FromArgb(o.UseSurface ? 60 : 28, 90, 160, 110)))
                g.FillPolygon(fill, new[] { p(0.02, 0.15), p(0.75, 0.2), p(0.75, 0.88), p(0.02, 0.8) });
            Tag(g, p(0.4, 0.22).X, p(0.4, 0.22).Y, "superficie", BreakStays);
            bool complete = heights.Missing == 0;
            using (var pen = new Pen(complete ? BreakStays : BreakGone, 2.2f)) g.DrawLines(pen, line.Select(v => p(v.X / 100, v.Y / 100)).ToArray());
            for (int i = 0; i < line.Count; i++)
            {
                var q = p(line[i].X / 100, line[i].Y / 100);
                if (i < 2) SamplePoint(g, q, null, BreakPoint);
                Tag(g, q.X, q.Y - 14, double.IsNaN(heights.Z[i]) ? "sin cota" : heights.Z[i].ToString("0.00", CultureInfo.InvariantCulture), double.IsNaN(heights.Z[i]) ? BreakGone : BreakStays);
            }
            var sources = new List<string>();
            if (o.UsePoints) sources.Add("puntos");
            if (o.UseSurface) sources.Add("superficie");
            if (o.Interpolate) sources.Add("interpolación");
            Info(g, r, true,
                LayersText(o.Layers),
                sources.Count == 0 ? "Elija algún método para asignar la cota" : "Cotas de: " + string.Join(", luego ", sources),
                complete ? "La línea de la muestra se convierte" : "Con un vértice sin cota, no se convierte");
        }
    }
}
