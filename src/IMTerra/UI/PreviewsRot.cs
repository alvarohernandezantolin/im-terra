using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vistas previas de la spec 051: verificar, exportar e importar líneas de rotura.

        static readonly Color RotMarkColor = Color.FromArgb(255, 220, 60);

        /// <summary>Cruce de dos tramos de la muestra (coordenadas 0..1).</summary>
        static PointF? SampleCross(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
        {
            double rx = bx - ax, ry = by - ay, sx = dx - cx, sy = dy - cy, den = rx * sy - ry * sx;
            if (Math.Abs(den) < 1e-12) return null;
            double u = ((cx - ax) * sy - (cy - ay) * sx) / den;
            return new PointF((float)(ax + u * rx), (float)(ay + u * ry));
        }

        static void RotVerifyPreview(Graphics g, Rectangle r, RotVerifySettings o)
        {
            Prepare(g, r);
            var p = SampleArea(r, out var area);
            // dos líneas que se cruzan; una con un punto sobre un tramo y un vértice suelto, y otra con un tramo fuera de la superficie
            var a = new[] { new PointF(0.08f, 0.30f), new PointF(0.50f, 0.52f), new PointF(0.92f, 0.70f) };
            var b = new[] { new PointF(0.15f, 0.78f), new PointF(0.62f, 0.45f), new PointF(0.85f, 0.18f) };
            using (var pen = new Pen(BreakStays, 2f)) { g.DrawLines(pen, a.Select(v => p(v.X, v.Y)).ToArray()); g.DrawLines(pen, b.Select(v => p(v.X, v.Y)).ToArray()); }
            foreach (var v in new[] { a[0], a[1], b[0], b[1], b[2] }) SamplePoint(g, p(v.X, v.Y), null, BreakPoint);
            var onLine = new PointF((a[1].X + a[2].X) / 2, (a[1].Y + a[2].Y) / 2);
            SamplePoint(g, p(onLine.X, onLine.Y), "73", BreakPoint);

            float rad = 9;
            Action<PointF, string> mark = (q, text) =>
            {
                var s = p(q.X, q.Y);
                using (var pen = new Pen(RotMarkColor, 1.8f)) g.DrawEllipse(pen, s.X - rad, s.Y - rad, 2 * rad, 2 * rad);
                Tag(g, s.X + 10, s.Y - 20, text, RotMarkColor);
            };
            var cross = SampleCross(a[1].X, a[1].Y, a[2].X, a[2].Y, b[0].X, b[0].Y, b[1].X, b[1].Y);
            var cross2 = SampleCross(a[0].X, a[0].Y, a[1].X, a[1].Y, b[0].X, b[0].Y, b[1].X, b[1].Y);
            var crossing = cross2 ?? cross;
            if (o.LooseVertices) mark(a[2], "vértice suelto");
            if (o.PointsOnLine) mark(onLine, "punto en línea");
            if (o.Crossings && crossing.HasValue) mark(crossing.Value, "cruce");
            if (o.Elevations) mark(b[1], "cota distinta");
            if (o.Segments)
            {
                var m = new PointF((b[1].X + b[2].X) / 2, (b[1].Y + b[2].Y) / 2);
                var s = p(m.X, m.Y);
                using (var pen = new Pen(RotMarkColor, 1.8f)) g.DrawEllipse(pen, s.X - 22, s.Y - 22, 44, 44);
                Tag(g, s.X + 14, s.Y + 22, "segmento sin incluir", RotMarkColor);
            }
            var classes = new List<string>();
            if (o.LooseVertices) classes.Add("sueltos");
            if (o.PointsOnLine) classes.Add("puntos en línea");
            if (o.Crossings) classes.Add("cruces");
            if (o.Elevations) classes.Add("cotas");
            if (o.Segments) classes.Add("superficie");
            Info(g, r, true,
                classes.Count == 0 ? "Elija alguna clase de error" : "Se comprueba: " + string.Join(", ", classes),
                o.Mode == ModoVerificarRot.Marcar ? "Cada error, un círculo de radio " + o.Radius.ToString("0.###", CultureInfo.InvariantCulture) + " en su capa de error" : "Punto «ERROR» en cada suelto; lo demás, círculos",
                o.Clean ? "Se borran antes las marcas anteriores" : "Se conservan las marcas anteriores");
        }

        static void RotExchangePreview(Graphics g, Rectangle r, FormatoRot format, string note1, string note2)
        {
            Prepare(g, r);
            var p = SampleArea(r, out var area);
            // la polilínea de la muestra y, al lado, cómo queda en el fichero
            var line = new[] { new PointF(0.06f, 0.20f), new PointF(0.20f, 0.55f), new PointF(0.38f, 0.40f), new PointF(0.46f, 0.85f) };
            using (var pen = new Pen(BreakStays, 2f)) g.DrawLines(pen, line.Select(v => p(v.X, v.Y)).ToArray());
            for (int i = 0; i < line.Length; i++) SamplePoint(g, p(line[i].X, line[i].Y), (101 + i).ToString(CultureInfo.InvariantCulture), BreakPoint);
            string[] text = format == FormatoRot.Numerado
                ? new[] { "ROT-LINEAS 5 Continuous", "101, 102, 103, 104", "", "ROT-ARCO 6 Continuous", ":ARC 12 14 0.4", "14, 15" }
                : new[] { "ROT-LINEAS 5 CONTINUOUS 0 0", "", "ROT-LINEAS 256 CONTINUOUS 0 0", "", "257.836 264.781 46.570", "258.914 274.491 46.760" };
            float x = area.Left + area.Width * 0.52f, y = area.Top + 6;
            using (var f = new Font("Consolas", 7.5f))
            using (var br = new SolidBrush(Color.FromArgb(200, 210, 220)))
                foreach (string s in text) { g.DrawString(s, f, br, x, y); y += 14; }
            Info(g, r, false, note1, note2);
        }

        static void RotExportPreview(Graphics g, Rectangle r, RotExportSettings o)
        {
            var layers = LayerListEditor.SplitLayers(o.Layers);
            RotExchangePreview(g, r, o.Format,
                o.Format == FormatoRot.Numerado ? "Números de punto; sin punto en un vértice, no se escribe" : "Coordenadas de los vértices; las 3D, con cota",
                layers.Count == 0 ? "Capas: las de roturas de la configuración" : "Capas: " + string.Join(", ", layers.Take(3)) + (layers.Count > 3 ? " y " + (layers.Count - 3) + " más" : ""));
        }

        static void RotImportPreview(Graphics g, Rectangle r, RotImportSettings o)
        {
            RotExchangePreview(g, r, o.Format,
                o.Format == FormatoRot.Numerado ? "Los números se buscan en los puntos; «C» cierra" : "Con cota, polilínea 3D; sin cota, 2D",
                o.DeleteLayers ? "Antes se borran (con aviso) las líneas de esas capas" : "Se añade a lo que ya haya en las capas");
        }
    }
}
