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
        // Vista previa de ITMASAS (spec 044): tramos de muestra pasados por el mismo núcleo que el comando (MassCurve y MassBlocks) y dibujados como lo hace
        // el programa de referencia: curva por tramos (desmonte rojo sobre el eje, terraplén azul bajo él) o bloques rectangulares con su texto; y la ficha con los parámetros.

        static void MassPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as MassCadOptions ?? new MassCadOptions();
            var inv = CultureInfo.InvariantCulture;
            var cutColor = Color.FromArgb(230, 90, 80); var fillColor = Color.FromArgb(90, 150, 230);

            // tramos de muestra: 20 tramos de 10 m con un terraplén, un desmonte y otro terraplén
            var st = new List<MassStretch>();
            for (int i = 0; i < 20; i++)
            {
                double net = i < 7 ? -(30 + 25 * Math.Sin(i * 0.45)) : i < 13 ? 20 + 35 * Math.Sin((i - 7) * 0.5) : -(60 + 12 * Math.Sin((i - 13) * 0.7));
                st.Add(new MassStretch { PkStart = 10 * i, Pk = 10 * (i + 1), Cut = (net > 0 ? net : 0) * o.CutFactor, Fill = (net < 0 ? -net : 0) * o.FillFactor });
            }
            var curves = MassCurve.Build(st); var blocks = MassBlocks.Build(st);
            var plot = new RectangleF(r.Left + 34, r.Top + 20, r.Width - 48, Math.Max(80, (r.Height - 170) * 0.8f));
            double xMax = 200, ext = o.Diagram == MasasTipo.Lineal ? Math.Max(Math.Max(curves.MaxCut, -curves.MinFill), 1) : Math.Max(blocks.Count == 0 ? 1 : blocks.Max(x => Math.Abs(x.Height)), 1) * 1.25;
            float midY = plot.Top + plot.Height / 2;
            Func<double, float> X = x => plot.Left + (float)(x / xMax * plot.Width);
            Func<double, float> Y = v => midY - (float)(v / ext * plot.Height / 2 * 0.9);

            // ejes y marcas (el programa de referencia: de 20 en 20 m de P.K. y cada intervalo de volumen)
            using (var axis = new Pen(Color.FromArgb(120, 130, 145), 1f))
            using (var green = new Pen(Color.FromArgb(70, 170, 100), 1.2f))
            using (var font = new Font("Segoe UI", 7f))
            using (var br = new SolidBrush(Color.FromArgb(170, 180, 190)))
            {
                g.DrawLine(axis, plot.Left, midY, plot.Right, midY);
                for (int k = 1; k * 20 <= xMax; k++) { g.DrawLine(axis, X(k * 20), midY - 3, X(k * 20), midY + 3); if (k % 2 == 0) g.DrawString((k * 20).ToString(inv), font, br, X(k * 20) - 8, plot.Bottom + 2); }
                g.DrawLine(green, plot.Left, Y(ext), plot.Left, Y(-ext));
                g.DrawLine(green, plot.Right, Y(ext), plot.Right, Y(-ext));
                if (o.HSeparators)
                    using (var sep = new Pen(Color.FromArgb(55, 65, 78), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot })
                    { g.DrawLine(sep, plot.Left, Y(ext * 0.5), plot.Right, Y(ext * 0.5)); g.DrawLine(sep, plot.Left, Y(-ext * 0.5), plot.Right, Y(-ext * 0.5)); }
                if (o.VSeparators)
                    using (var sep = new Pen(Color.FromArgb(55, 65, 78), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot })
                        for (int k = 1; k * 20 < xMax; k++) g.DrawLine(sep, X(k * 20), Y(ext), X(k * 20), Y(-ext));
                g.DrawString("PK", font, br, plot.Right - 12, midY - 14);
                g.DrawString("Volumen", font, br, plot.Left - 30, plot.Top - 12);
            }

            if (o.Diagram == MasasTipo.Lineal)
            {
                foreach (var set in new[] { new KeyValuePair<List<double[]>, Color>(curves.Cut, cutColor), new KeyValuePair<List<double[]>, Color>(curves.Fill, fillColor) })
                {
                    var pts = set.Key.Select(v => new PointF(X(v[0]), Y(v[1]))).ToArray();
                    if (pts.Length < 3) continue;
                    using (var b = new SolidBrush(Color.FromArgb(90, set.Value))) g.FillPolygon(b, pts);
                    using (var pen = new Pen(set.Value, 1.5f)) g.DrawPolygon(pen, pts);
                }
            }
            else
            {
                using (var font = new Font("Segoe UI", 7.5f))
                    foreach (var b in blocks)
                    {
                        float x0 = X(b.PkStart), x1 = X(b.PkEnd), yh = Y(b.Height), y0 = midY;
                        var rc = new RectangleF(x0, Math.Min(y0, yh), x1 - x0, Math.Abs(yh - y0));
                        var c = b.IsCut ? cutColor : fillColor;
                        using (var br = new SolidBrush(Color.FromArgb(90, c))) g.FillRectangle(br, rc);
                        using (var pen = new Pen(c, 1.5f)) g.DrawRectangle(pen, rc.X, rc.Y, rc.Width, rc.Height);
                        string t = b.Label;
                        var sz = g.MeasureString(t, font);
                        g.DrawString(t, font, Brushes.White, (x0 + x1) / 2 - sz.Width / 2, b.IsCut ? rc.Top - sz.Height : rc.Bottom + 1);
                    }
            }

            string cut = o.CutFactor.ToString("0.###", inv), fill = o.FillFactor.ToString("0.###", inv);
            Info(g, r, false,
                (o.Source == MasasOrigen.DosTra ? "Dos .TRA" : "Segmento") + "   ·   factores " + cut + " / " + fill,
                (o.Diagram == MasasTipo.Lineal ? "Lineal (volumen por tramo)" : "Acumulado (bloques D/T)") + "   ·   marcas cada " + o.HInterval.ToString("0.###", inv) + " m y " + o.VInterval.ToString("0.###", inv) + " m³",
                "Escalas " + o.HScale.ToString("0.###", inv) + " / " + o.VScale.ToString("0.###", inv) + "   ·   texto " + o.TextHeight.ToString("0.###", inv) + "   ·   separadores " + (o.HSeparators ? "horizontales" : "") + (o.HSeparators && o.VSeparators ? " y " : "") + (o.VSeparators ? "verticales" : "") + (!o.HSeparators && !o.VSeparators ? "ninguno" : ""),
                string.IsNullOrWhiteSpace(o.DmsFile) ? "Sin fichero .DMS" : (o.OpenExisting ? "Abre " : "Escribe ") + System.IO.Path.GetFileName(o.DmsFile));
            Note(g, r, "Rojo: desmonte (sobre el eje). Azul: terraplén (bajo él). Muestra con datos de ejemplo.");
        }
    }
}
