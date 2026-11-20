using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        /// <summary>
        /// Cubicación: sección de dos superficies con el desmonte (la primera por encima) y el terraplén, la retícula de celdas
        /// con el contorno / el filtro que se elijan y, en la ficha, los parámetros.
        /// </summary>
        static void VolumePreview(Graphics g, Rectangle r, VolumeCadOptions o)
        {
            Prepare(g, r);
            var cut = Color.FromArgb(214, 140, 60);   // desmonte
            var fill = Color.FromArgb(80, 160, 220);  // terraplén
            var area = new RectangleF(r.Left + 18, r.Top + 24, r.Width - 36, (r.Height - 100) * 0.42f);
            int n = 36;
            Func<double, double> z1 = x => 0.5 + 0.18 * Math.Sin(x * 5.2) + 0.15 * x;
            Func<double, double> z2 = x => 0.55 + 0.04 * Math.Sin(x * 3) + 0.1 * x + 0.0;
            // Sección: relleno entre las dos curvas, desmonte donde la primera queda por encima
            var pts1 = new List<PointF>(); var pts2 = new List<PointF>();
            for (int i = 0; i <= n; i++)
            {
                double x = (double)i / n;
                pts1.Add(new PointF(area.Left + area.Width * (float)x, area.Bottom - area.Height * (float)z1(x) * 0.9f));
                pts2.Add(new PointF(area.Left + area.Width * (float)x, area.Bottom - area.Height * (float)z2(x) * 0.9f));
            }
            for (int i = 0; i < n; i++)
            {
                bool up = (z1((i + 0.5) / n) - z2((i + 0.5) / n)) > 0;
                var quad = new[] { pts1[i], pts1[i + 1], pts2[i + 1], pts2[i] };
                using (var b = new SolidBrush(Color.FromArgb(150, up ? cut : fill))) g.FillPolygon(b, quad);
            }
            using (var pen = new Pen(Color.FromArgb(235, 235, 235), 1.6f)) g.DrawLines(pen, pts1.ToArray());
            using (var pen = new Pen(Color.FromArgb(150, 200, 150), 1.6f)) g.DrawLines(pen, pts2.ToArray());
            Tag(g, area.Left + 4, area.Top - 2, "Superficie 1", InfoText);
            Tag(g, area.Right - 60, area.Bottom + 2, "Superficie 2", InfoText);

            // Planta: retícula de celdas coloreadas por tipo, con el contorno y la mancha del filtro
            var map = new RectangleF(r.Left + 18, area.Bottom + 28, r.Width - 36, r.Bottom - area.Bottom - 28 - 12);
            int cols = 22, rows = 9;
            float cw = map.Width / cols, ch = map.Height / rows;
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    double v = Math.Sin(i * 0.55) * Math.Cos(j * 0.7) + 0.25 * Math.Sin(i * 0.2 + j);
                    bool isCut = v > 0.1, isFill = v < -0.1;
                    bool skipped = o.UseZFilter && (i + j) % 7 == 0;
                    var rc = new RectangleF(map.Left + i * cw, map.Top + j * ch, cw - 1, ch - 1);
                    if (skipped) { using (var pen = new Pen(Color.FromArgb(90, 100, 110), 1f) { DashStyle = DashStyle.Dot }) g.DrawRectangle(pen, rc.X, rc.Y, rc.Width, rc.Height); continue; }
                    Color c = isCut ? cut : isFill ? fill : Color.FromArgb(70, 80, 90);
                    if (!isCut && !isFill && !o.DrawNoVolume && o.DrawMap) c = Color.FromArgb(45, 52, 60);
                    int k = (int)Math.Min(4, Math.Abs(v) * 4);
                    using (var b = new SolidBrush(Color.FromArgb(o.DrawMap ? 90 + k * 30 : 120, c))) g.FillRectangle(b, rc);
                }
            if (o.UseContour)
            {
                var poly = new[] { new PointF(map.Left + cw * 3, map.Top + ch * 1), new PointF(map.Left + cw * 18, map.Top + ch * 2), new PointF(map.Left + cw * 19, map.Top + ch * 7), new PointF(map.Left + cw * 5, map.Top + ch * 8) };
                using (var pen = new Pen(Color.FromArgb(255, 213, 79), 2f)) g.DrawPolygon(pen, poly);
            }
            Tag(g, map.Left + 2, map.Top - 12, o.Method == MetodoCubicacion.Mallas ? "Celdas de cuatro nodos" : "Intersección de triángulos", InfoText);

            string cut2 = o.CutFactor.ToString("0.###", CultureInfo.InvariantCulture), fill2 = o.FillFactor.ToString("0.###", CultureInfo.InvariantCulture);
            Info(g, r, false,
                "Método: " + (o.Method == MetodoCubicacion.Mallas ? "mallas, celda " + (o.CellSize > 0 ? o.CellSize.ToString("0.###", CultureInfo.InvariantCulture) + " m" : "de las mallas") + ", mínima " + o.MinDifference.ToString("0.###", CultureInfo.InvariantCulture) + " m" : "triangulación exacta"),
                "Factores " + cut2 + " / " + fill2 + (o.InitialCut != 0 || o.InitialFill != 0 ? " y volúmenes iniciales " + o.InitialCut.ToString("0.###", CultureInfo.InvariantCulture) + " / " + o.InitialFill.ToString("0.###", CultureInfo.InvariantCulture) : ""),
                (o.UseContour ? "Contorno designado" + (o.TopsoilThickness > 0 ? " con " + o.TopsoilThickness.ToString("0.###", CultureInfo.InvariantCulture) + " m de tierra vegetal" : "") : "Toda la zona común")
                    + (o.UseZFilter ? "; cotas " + o.ZMin.ToString("0.###", CultureInfo.InvariantCulture) + " a " + o.ZMax.ToString("0.###", CultureInfo.InvariantCulture) : ""),
                (o.IdentifyZones ? "Zonas " + (string.IsNullOrWhiteSpace(o.ZonePrefix) ? "Vol" : o.ZonePrefix) + "1, 2…" + (o.ZoneSeparate ? " por tipo" : "") : "Sin zonas") + (string.IsNullOrWhiteSpace(o.CutLayers) && string.IsNullOrWhiteSpace(o.FillLayers) ? "" : "; con capas de volúmenes"),
                o.DrawMap ? "Mapa en " + o.CutLayer + " y " + o.FillLayer : "Sin mapa");
            Note(g, r, "Naranja: desmonte (la primera superficie queda por encima). Azul: terraplén. Punteado: celdas fuera del filtro.");
        }
    }
}
