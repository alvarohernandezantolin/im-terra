using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using IMTerra.Cad;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vistas previas de los mapas del terreno (spec 023): un relieve de muestra pintado con las opciones actuales.

        const int TCols = 26, TRows = 14;

        static double TerrainZ(double x, double y)
        {
            // dos lomas y un valle: x, y en [0, 1]
            return 0.55 * Math.Exp(-((x - 0.3) * (x - 0.3) + (y - 0.45) * (y - 0.45)) / 0.03)
                 + 0.35 * Math.Exp(-((x - 0.75) * (x - 0.75) + (y - 0.6) * (y - 0.6)) / 0.02) + 0.12 * x;
        }

        static GridDem SampleGrid()
        {
            var d = new float[TCols * TRows];
            for (int r = 0; r < TRows; r++)
                for (int c = 0; c < TCols; c++) d[r * TCols + c] = (float)(TerrainZ(c / (double)(TCols - 1), 1 - r / (double)(TRows - 1)) * 100);
            return new GridDem(TCols, TRows, 0, TRows, 1, 1, d);
        }

        static Color Col(int rgb) { return Color.FromArgb(rgb & 255, (rgb >> 8) & 255, (rgb >> 16) & 255); }

        static void TerrainPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var grid = SampleGrid();
            var area = new RectangleF(r.Left + 16, r.Top + 24, r.Width - 32, (r.Height - 110) * 1.0f);
            float cw = area.Width / (TCols - 1), ch = area.Height / (TRows - 1);
            Func<int, int, RectangleF> cell = (c, rr) => new RectangleF(area.Left + c * cw, area.Top + rr * ch, cw + 0.6f, ch + 0.6f);
            string[] info;
            string note;
            var tri = TerrainTriangles.From(grid);
            Action<int[], Palette> paintTri = (colors, pal) =>
            {
                for (int i = 0; i < tri.Count; i++)
                {
                    if (colors[i] < 0) continue;
                    var pts = new[]
                    {
                        new PointF(area.Left + (float)tri.X[3 * i] * cw - cw / 2, area.Top + (TRows - 1 - ((float)tri.Y[3 * i] - 0.5f)) * ch - ch / 2 - ch * 0.0f),
                        new PointF(area.Left + (float)tri.X[3 * i + 1] * cw - cw / 2, area.Top + (TRows - 1 - ((float)tri.Y[3 * i + 1] - 0.5f)) * ch - ch / 2),
                        new PointF(area.Left + (float)tri.X[3 * i + 2] * cw - cw / 2, area.Top + (TRows - 1 - ((float)tri.Y[3 * i + 2] - 0.5f)) * ch - ch / 2)
                    };
                    using (var b = new SolidBrush(Col(colors[i]))) g.FillPolygon(b, pts);
                }
            };

            if (opt is MapHeightOptions h)
            {
                var pal = HeightMap.AutoPalette(grid, Math.Max(1, h.Intervals), DefaultPalettes.Base(h.PaletteName), h.InvertColors);
                var hc = HeightMap.Compute(grid, pal);
                for (int rr = 0; rr < hc.Rows; rr++)
                    for (int c = 0; c < hc.Cols; c++)
                        using (var b = new SolidBrush(Col(pal.Intervals[Math.Max(0, hc.Class[rr * hc.Cols + c])].Color))) g.FillRectangle(b, cell(c, rr));
                info = new[] { "Cota máxima de los cuatro nodos de cada celda", h.Intervals + " intervalos de " + h.PaletteName + (h.InvertColors ? " invertida" : ""), (h.Output == SalidaMapa.Caras3D ? "Caras 3D en " : "Imagen en ") + h.Layer };
                note = "Cada celda toma el color del intervalo de su nodo más alto.";
            }
            else if (opt is MapSlopeOptions s)
            {
                var pos = DefaultPalettes.Slope(false); var neg = DefaultPalettes.Slope(true);
                var so = new SlopeMapOptions { Direction = SlopeDirection.Max, Positive = pos, ApplyRange = s.ApplyRange, RangeMin = s.RangeMin, RangeMax = s.RangeMax, IgnoreSign = s.IgnoreSign };
                if (s.Direction != DireccionPendiente.Maxima)
                {
                    so.Direction = s.Direction == DireccionPendiente.NorteSur ? SlopeDirection.NorthSouth : s.Direction == DireccionPendiente.SurNorte ? SlopeDirection.SouthNorth : s.Direction == DireccionPendiente.EsteOeste ? SlopeDirection.EastWest : SlopeDirection.WestEast;
                    so.Negative = neg;
                }
                var res = SlopeMap.Compute(tri, so);
                paintTri(Enumerable.Range(0, tri.Count).Select(i => SlopeMap.ColorOf(res, so, i)).ToArray(), pos);
                info = new[] { "Pendiente " + (s.Direction == DireccionPendiente.Maxima ? "máxima" : "en la dirección " + s.Direction), s.ApplyRange ? "Rango " + s.RangeMin.ToString("0.##", CultureInfo.InvariantCulture) + " a " + s.RangeMax.ToString("0.##", CultureInfo.InvariantCulture) + " %" : "Sin rango", s.ZoneContours ? "Con contornos de zonas" : "Sin contornos de zonas", res.Uncolored + " triángulos sin color en la muestra" };
                note = "Un color por triángulo según su pendiente; con una dirección, positiva si sube.";
            }
            else if (opt is MapAspectOptions)
            {
                var pal = DefaultPalettes.Aspect();
                var cls = AspectMap.Compute(tri, pal, out _);
                paintTri(cls.Select(c => c < 0 ? -1 : pal.Intervals[c].Color).ToArray(), pal);
                info = new[] { "Orientación del descenso en 8 sectores de 50 gon", "N, NE, E, SE, S, SW, W, NW", "Triángulo horizontal: sin color" };
                note = "Color según hacia dónde mira cada ladera.";
            }
            else if (opt is MapArrowOptions a)
            {
                using (var b = new SolidBrush(Color.FromArgb(60, 70, 80))) g.FillRectangle(b, area);
                var arrows = ArrowMap.Compute(tri, a.ScaleFactor, a.Decimals);
                using (var pen = new Pen(Color.FromArgb(235, 235, 235), 1f))
                    foreach (var ar in arrows)
                    {
                        float sx = area.Left + ((float)ar.X - 0.5f) * cw + cw / 2, sy = area.Top + (TRows - 1 - ((float)ar.Y - 0.5f)) * ch - ch / 2 + 0;
                        float len = (float)ar.Scale * cw;
                        double ang = ar.Rotation + Math.PI / 2;   // dirección del descenso (matemática)
                        float ex = sx + (float)Math.Cos(ang) * len, ey = sy - (float)Math.Sin(ang) * len;
                        g.DrawLine(pen, sx, sy, ex, ey);
                    }
                info = new[] { "Una flecha por triángulo hacia el descenso", "Tamaño " + a.ScaleFactor.ToString("0.##", CultureInfo.InvariantCulture) + " × la extensión del triángulo", a.ShowText ? "Con pendiente en % (" + a.Decimals + " decimales)" : "Sin rótulo" };
                note = "Posición y tamaño de las flechas: diseño de IM-Terra.";
            }
            else if (opt is MapRoughnessOptions q)
            {
                var rough = Roughness.Compute(grid);
                float min = rough.Where(v => !float.IsNaN(v)).Min(), max = rough.Where(v => !float.IsNaN(v)).Max();
                var pal = Palette.Auto(min, max, Math.Max(1, q.Intervals), DefaultPalettes.Base(q.PaletteName), false);
                for (int rr = 0; rr < TRows; rr++)
                    for (int c = 0; c < TCols; c++)
                    {
                        float v = rough[rr * TCols + c];
                        using (var b = new SolidBrush(float.IsNaN(v) ? Color.Black : Col(pal.Intervals[Math.Max(0, pal.Classify(v))].Color))) g.FillRectangle(b, cell(c, rr));
                    }
                info = new[] { "Máximo menos mínimo de la ventana 3×3", q.Intervals + " intervalos de " + q.PaletteName, "Imagen en " + q.Layer + (q.SaveMde ? " y malla .MDE" : "") };
                note = "El borde de la malla queda sin dato (negro).";
            }
            else if (opt is MapViewshedOptions v2)
            {
                var o = new ViewshedOptions { MaxDistance = 0 };
                o.Observers.Add(new ViewshedObserver(grid.CellX(5), grid.CellY(7), Math.Max(0.1, v2.ObserverHeight) * 10));
                var res = Viewshed.Compute(grid, o);
                Color vis = CadUtil.AciColor((short)v2.VisibleColor), hid = CadUtil.AciColor((short)v2.HiddenColor);
                for (int rr = 0; rr < TRows; rr++)
                    for (int c = 0; c < TCols; c++)
                        using (var b = new SolidBrush(res.Visible[rr * TCols + c] ? vis : hid)) g.FillRectangle(b, cell(c, rr));
                using (var pen = new Pen(Color.White, 2f)) { g.DrawEllipse(pen, area.Left + 5 * cw - 5, area.Top + 7 * ch - 5, 10, 10); }
                info = new[] { "Visible desde el observador (altura " + v2.ObserverHeight.ToString("0.##", CultureInfo.InvariantCulture) + " m)", v2.MaxDistance > 0 ? "Hasta " + v2.MaxDistance.ToString("0.##", CultureInfo.InvariantCulture) + " m" : "Sin límite de distancia", "Visible " + res.VisiblePercent.ToString("0.#", CultureInfo.InvariantCulture) + " % en la muestra" };
                note = "El punto blanco es el observador. Oculto y sin dato, en el color de lo oculto.";
            }
            else if (opt is MapSightLineOptions l)
            {
                using (var b = new SolidBrush(Color.FromArgb(60, 70, 80))) g.FillRectangle(b, area);
                // perfil del terreno a lo largo de una fila y línea visual
                var pts = new List<PointF>();
                var profile = new List<double>();
                for (int c = 0; c < TCols; c++) profile.Add(grid.Data[7 * TCols + c]);
                double zmax = profile.Max() * 1.3;
                for (int c = 0; c < TCols; c++) pts.Add(new PointF(area.Left + c * cw, area.Bottom - (float)(profile[c] / zmax) * area.Height));
                using (var pen = new Pen(Color.FromArgb(150, 200, 150), 1.5f)) g.DrawLines(pen, pts.ToArray());
                double eye = profile[1] + l.EyeHeight * 10, maxS = double.NegativeInfinity;
                for (int c = 2; c < TCols; c++)
                {
                    double slope = (profile[c] - eye) / (c - 1);
                    bool visible = slope >= maxS; maxS = Math.Max(maxS, slope);
                    using (var pen = new Pen(CadUtil.AciColor((short)(visible ? l.VisibleColor : l.HiddenColor)), 3f)) g.DrawLine(pen, pts[c - 1], pts[c]);
                }
                info = new[] { "Altura del observador " + l.EyeHeight.ToString("0.##", CultureInfo.InvariantCulture) + " m", "Intervalo de discretización " + l.Interval.ToString("0.##", CultureInfo.InvariantCulture) + " m", "Capa " + l.Layer };
                note = "Tramos visibles y no visibles de la línea sobre el terreno (diseño de IM-Terra).";
            }
            else if (opt is MapHillshadeOptions hs)
            {
                var sh = Hillshade.Compute(grid, hs.Azimuth, hs.Altitude, hs.ZFactor * 0.1);
                for (int rr = 0; rr < TRows; rr++)
                    for (int c = 0; c < TCols; c++)
                    {
                        int v = sh[rr * TCols + c];
                        using (var b = new SolidBrush(v == 0 ? Color.Black : Color.FromArgb(v, v, v))) g.FillRectangle(b, cell(c, rr));
                    }
                info = new[] { "Luz de azimut " + hs.Azimuth.ToString("0.#", CultureInfo.InvariantCulture) + "° y altitud " + hs.Altitude.ToString("0.#", CultureInfo.InvariantCulture) + "°", "Factor vertical " + hs.ZFactor.ToString("0.##", CultureInfo.InvariantCulture), "Imagen de 8 bits en " + hs.Layer };
                note = "Claro = luz directa; negro = sin luz o sin dato.";
            }
            else return;
            Info(g, r, false, info);
            Note(g, r, note);
        }
    }
}
