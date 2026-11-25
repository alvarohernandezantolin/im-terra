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
        // Vistas previas de la edición de mallas (spec 022a): una malla de muestra «antes» (izquierda) y «después» (derecha) con las opciones actuales.

        static GridDem GridSample(bool spikes, bool holes)
        {
            const int n = 18, m = 10;
            var d = new float[n * m];
            var rnd = new Random(3);
            for (int r = 0; r < m; r++)
                for (int c = 0; c < n; c++)
                    d[r * n + c] = (float)(100 + 3 * Math.Sin(c / 3.0) + 2 * Math.Cos(r / 2.0) + 0.15 * c + (spikes ? 0.25 * (rnd.NextDouble() - 0.5) : 0));
            if (spikes) { d[3 * n + 5] += 9; d[6 * n + 12] -= 8; d[7 * n + 3] += 6; }
            if (holes) { for (int r = 3; r < 6; r++) for (int c = 8; c < 11; c++) d[r * n + c] = float.NaN; d[7 * n + 4] = float.NaN; d[0] = d[1] = d[n] = float.NaN; }
            return new GridDem(n, m, 0, m, 1, 1, d);
        }

        static void DrawGridPanel(Graphics g, RectangleF area, GridDem grid, double zMin, double zMax)
        {
            float cw = area.Width / grid.Cols, ch = area.Height / grid.Rows;
            for (int r = 0; r < grid.Rows; r++)
                for (int c = 0; c < grid.Cols; c++)
                {
                    float z = grid.Data[r * grid.Cols + c];
                    var rc = new RectangleF(area.Left + c * cw, area.Top + r * ch, cw + 0.6f, ch + 0.6f);
                    if (float.IsNaN(z)) { using (var b = new SolidBrush(Color.FromArgb(25, 28, 32))) g.FillRectangle(b, rc); continue; }
                    double t = zMax > zMin ? (z - zMin) / (zMax - zMin) : 0.5;
                    t = Math.Max(0, Math.Min(1, t));
                    using (var b = new SolidBrush(Color.FromArgb((int)(60 + 190 * t), (int)(110 + 100 * (1 - Math.Abs(2 * t - 1))), (int)(230 - 190 * t)))) g.FillRectangle(b, rc);
                }
        }

        static void GridPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            GridDem before = GridSample(opt is GridDespikeOptions || opt is GridFilterOptions || opt is GridSmoothOptions, opt is GridOutputOptions && !(opt is GridCreateOptions) && !(opt is GridSmoothOptions) && !(opt is GridDespikeOptions) && !(opt is GridFilterOptions) && !(opt is GridResampleOptions) && !(opt is GridShiftOptions) && !(opt is GridMergeOptions));
            GridDem after = before;
            string[] info;
            string note;
            if (opt is GridSmoothOptions s)
            {
                after = GridSmooth.Apply(before, Math.Max(0.5, s.Radius), Math.Max(1, s.Iterations), out var rep);
                info = new[] { "Media de la ventana de radio " + s.Radius.ToString("0.##", CultureInfo.InvariantCulture) + " m", s.Iterations + " iteraciones", s.UseContour ? "Solo dentro del contorno" : "Toda la malla" };
                note = "Izquierda: antes; derecha: después. El ruido y los picos se difuminan.";
            }
            else if (opt is GridDespikeOptions d)
            {
                double tol = d.Tolerance > 0 ? d.Tolerance : GridDespike.DefaultTolerance(before);
                after = GridDespike.Apply(before, Math.Max(1, d.RadiusCells), Math.Max(1, d.Iterations), tol, out int mod);
                info = new[] { "Radio " + d.RadiusCells + " celdas, " + d.Iterations + " iteraciones", "Tolerancia " + tol.ToString("0.##", CultureInfo.InvariantCulture) + " m", mod + " vértices modificados en la muestra" };
                note = "Los nodos que sobresalen o se hunden solos vuelven al nivel de su entorno.";
            }
            else if (opt is GridFilterOptions f)
            {
                after = GridFilter.Apply(before, f.UseRange ? 95 : double.MinValue, f.UseRange ? 106 : double.MaxValue, f.MaxDiff, Math.Max(1, f.RadiusCells), out int rm);
                info = new[] { f.UseRange ? "Cotas válidas " + f.ZMin.ToString("0.##", CultureInfo.InvariantCulture) + " a " + f.ZMax.ToString("0.##", CultureInfo.InvariantCulture) + " (la muestra usa 95-106)" : "Sin intervalo de cotas", f.MaxDiff > 0 ? "Diferencia máxima con la mediana " + f.MaxDiff.ToString("0.##", CultureInfo.InvariantCulture) + " m" : "Sin diferencia máxima", rm + " nodos pasan a sin dato" };
                note = "Los nodos filtrados quedan en negro (sin dato).";
            }
            else if (opt is GridResampleOptions rs)
            {
                after = GridResample.Apply(before, Math.Max(0.4, Math.Min(4, rs.NewCell / 5.0)));
                info = new[] { "Nueva celda " + rs.NewCell.ToString("0.##", CultureInfo.InvariantCulture) + " m (la muestra la escala)", rs.UseWindow ? "Con ventana" : "Toda la malla", "Interpolación bilineal" };
                note = "La malla de la derecha tiene otra densidad de nodos.";
            }
            else if (opt is GridShiftOptions sh)
            {
                after = GridShift.Apply(before, sh.DX, sh.DY, sh.DZ);
                info = new[] { "Desplazamiento (" + sh.DX.ToString("0.##", CultureInfo.InvariantCulture) + ", " + sh.DY.ToString("0.##", CultureInfo.InvariantCulture) + ", " + sh.DZ.ToString("0.##", CultureInfo.InvariantCulture) + ") m", "La forma no cambia" };
                note = "Se mueve toda la malla; las cotas suben o bajan en Z.";
            }
            else if (opt is GridMergeOptions mg)
            {
                var a = GridSample(false, false);
                var b2 = GridShift.Apply(GridSample(false, false), 8, -4, 4);
                after = GridMerge.Apply(new List<GridDem> { a, b2 }, mg.Cell);
                info = new[] { mg.Cell > 0 ? "Celda " + mg.Cell.ToString("0.##", CultureInfo.InvariantCulture) + " m" : "Celda de la primera malla", "En el solape prevalece la última" };
                note = "Dos mallas de muestra, la segunda desplazada, fusionadas.";
            }
            else if (opt is GridCreateOptions c)
            {
                after = GridResample.Apply(before, Math.Max(0.5, Math.Min(3, c.CellSize / 5.0)));
                info = new[] { "Origen: " + c.Source, "Celda " + c.CellSize.ToString("0.##", CultureInfo.InvariantCulture) + " m (la muestra la escala)", c.UseContour ? "Con contorno" : "Sin contorno" };
                note = "Nodos en múltiplos de la celda; menos celda = más nodos.";
            }
            else if (opt is GridInfoOptions io)
            {
                var gi = GridInfo.Compute(before, Math.Max(1, Math.Min(40, io.Bins)));
                var area = new RectangleF(r.Left + 18, r.Top + 30, r.Width - 36, r.Height * 0.45f);
                int max = Math.Max(1, gi.Histogram.Max());
                float bw = area.Width / gi.Histogram.Length;
                for (int i = 0; i < gi.Histogram.Length; i++)
                {
                    float h = area.Height * gi.Histogram[i] / max;
                    using (var b = new SolidBrush(Color.FromArgb(110, 170, 230))) g.FillRectangle(b, area.Left + i * bw, area.Bottom - h, bw - 1, h);
                }
                Info(g, r, false, "Histograma de cotas de " + gi.Histogram.Length + " intervalos", "Áreas 2D " + gi.Area2D.ToString("0.#", CultureInfo.InvariantCulture) + " m² y 3D " + gi.Area3D.ToString("0.#", CultureInfo.InvariantCulture) + " m² (muestra)");
                Note(g, r, "Informe de límites, dimensiones, áreas, nodos con y sin cota.");
                return;
            }
            else
            {
                // rellenar huecos, vaciar y leer: opciones comunes
                after = GridFillHoles.Apply(before, out int filled);
                info = new[] { filled + " vértices rellenados en la muestra", "Solo los huecos cerrados", "El hueco del borde no se toca" };
                note = "Izquierda: con huecos; derecha: rellenos.";
            }
            double zmin = before.MinZ - 1, zmax = before.MaxZ + 1;
            float half = (r.Width - 44) / 2f;
            var left = new RectangleF(r.Left + 14, r.Top + 26, half, (r.Height - 110) * 0.8f);
            var right = new RectangleF(r.Left + 30 + half, r.Top + 26, half, left.Height);
            DrawGridPanel(g, left, before, zmin, zmax);
            DrawGridPanel(g, right, after, zmin, zmax);
            Tag(g, left.Left, left.Top - 12, "Antes", InfoText);
            Tag(g, right.Left, right.Top - 12, "Después", InfoText);
            Info(g, r, false, info);
            Note(g, r, note);
        }
    }
}
