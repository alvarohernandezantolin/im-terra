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
        // Vista previa de los comandos de dibujo de transversales (spec 034b): la disposición de la matriz (celdas numeradas, orden, sentido) con unos perfiles de muestra
        // y, para el resto de comandos, un perfil de muestra con lo que cada uno añade.

        static TraDocument CrossDrawSampleDoc(int n)
        {
            var d = new TraDocument();
            for (int i = 0; i < n; i++)
            {
                var p = CrossSampleProfile();
                p.Pk = i * 20;
                foreach (var t in p.Points) t.Elevation += i * 0.15;
                d.Profiles.Add(p);
            }
            return d;
        }

        static void CrossDrawPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var od = opt as CrossDrawCadOptions;
            if (od == null)
            {
                string note = "Corte de muestra (PK 100).";
                var doc1 = CrossDrawSampleDoc(1);
                var o1 = new CrossDrawOptions { Rows = 1, Columns = 1, ElevationsOnProfile = true, DistancesOnProfile = true, SlopesOnProfile = true, VerticalProfileTexts = true, CircleMarks = true, Guitar = false };
                if (opt is CrossPlanCadOptions) note = "Planta: una línea por tramo del corte, con el número, el P.K. y las pendientes si se piden.";
                else if (opt is CrossProjPolOptions) note = "Proyectar polilíneas: una marca (o un bloque de alzado) donde la polilínea 3D cruza cada perfil.";
                else if (opt is CrossProjPunOptions) note = "Proyectar puntos: cada punto, en el perfil de su P.K., con su distancia y su cota.";
                else if (opt is CrossAnnotateCadOptions) note = "Rotular: la distancia al eje y la cota del punto designado.";
                else if (opt is CrossFindOptions) note = "Buscar: lista las matrices dibujadas por su título.";
                else if (opt is CrossDeleteOptions) note = "Borrar: quita los perfiles de la matriz (todos o los P.K. indicados) con sus entidades.";
                DrawPlanSample(g, r, CrossDrawer.Build(doc1, o1, new XYZ(0, 0, 0), "Muestra"), 0, 70);
                Note(g, r, note);
                return;
            }
            const int n = 7;
            var core = od.ToCore();
            var doc = CrossDrawSampleDoc(n);
            if (od.ShowSkew) { core.SkewLayout = true; for (int i = 0; i < doc.Profiles.Count; i++) doc.Profiles[i].Skew = (i % 2 == 0 ? 20 : -30); } // muestra con esviajes para ver el rótulo «Esv=»
            var L = CrossLayout.Build(doc, core, new XYZ(0, 0, 0));
            float margin = 16, top = 56, w = r.Width - 2 * margin, h = r.Height - top - 44;
            double totalW = L.Columns * L.PitchX - CrossLayout.GapX, totalH = L.Rows * L.PitchY - CrossLayout.GapY;
            float sc = (float)Math.Min(w / totalW, h / totalH);
            using (var cell = new Pen(Color.FromArgb(0, 190, 210), 1.2f))
            using (var txt = new SolidBrush(Color.FromArgb(220, 230, 240)))
            using (var first = new SolidBrush(Color.FromArgb(70, 240, 150, 60)))
            using (var f = new Font("Segoe UI", Math.Max(6f, Math.Min(11f, sc * 12f)), FontStyle.Bold))
            {
                foreach (var c in L.Cells)
                {
                    float x = r.Left + margin + (float)(c.Left - 0) * sc, y = r.Top + top + (float)((0 - c.Top)) * sc;
                    float cw = (float)L.CellLength * sc, ch = (float)L.CellHeight * sc;
                    if (c.Number == 1) g.FillRectangle(first, x, y, cw, ch);
                    g.DrawRectangle(cell, x, y, cw, ch);
                    g.DrawString(c.Number.ToString(CultureInfo.InvariantCulture), f, txt, x + 2, y + 1);
                }
            }
            string order = od.Order == OrdenDibujoTra.Invertido ? "el perfil 1 abajo de su columna" : "el perfil 1 arriba a la izquierda";
            Info(g, r, true, n + " perfiles de muestra en " + L.Rows + " × " + L.Columns, od.DrawLayers ? "con las capas de firme del segmento (capa CAPASFIRME)" : "sin capas de firme", "celda " + L.CellLength.ToString("0.##", CultureInfo.InvariantCulture) + " × " + L.CellHeight.ToString("0.##", CultureInfo.InvariantCulture) + ", paso " + L.PitchX.ToString("0.##", CultureInfo.InvariantCulture) + " × " + L.PitchY.ToString("0.##", CultureInfo.InvariantCulture));
            Note(g, r, "Disposición por columnas, de arriba abajo; " + order + ".");
        }

        /// <summary>Dibuja un plan de muestra (líneas, polilíneas y círculos) escalado al rectángulo, desde la altura <paramref name="y0"/> hasta <paramref name="y1"/> bajo el origen.</summary>
        static void DrawPlanSample(Graphics g, Rectangle r, DrawPlan plan, double ymin, double ymax)
        {
            var terr = plan.Items.Where(p => p.Kind == DrawKind.Polyline).ToList();
            if (terr.Count == 0) return;
            var all = plan.Items.Where(p => p.Kind == DrawKind.Polyline || p.Kind == DrawKind.Circle || p.Kind == DrawKind.Line).SelectMany(p => p.Points).ToList();
            double x0 = all.Min(q => q.X), x1 = all.Max(q => q.X), y0 = terr.SelectMany(p => p.Points).Min(q => q.Y) - 6, y1 = terr.SelectMany(p => p.Points).Max(q => q.Y) + 6;
            float W = r.Width - 40, H = r.Height - 160;
            Func<XYZ, PointF> map = q => new PointF(r.Left + 20 + (float)((q.X - x0) / Math.Max(1e-6, x1 - x0) * W), r.Top + 70 + (float)(H - (q.Y - y0) / Math.Max(1e-6, y1 - y0) * H));
            using (var line = new Pen(Color.FromArgb(0, 190, 210), 2f))
            using (var small = new Pen(Color.FromArgb(150, 220, 230, 240), 1f))
                foreach (var p in plan.Items)
                {
                    if (p.Kind == DrawKind.Polyline) g.DrawLines(line, p.Points.Select(map).ToArray());
                    else if (p.Kind == DrawKind.Line && p.Layer.EndsWith("-EJE", StringComparison.OrdinalIgnoreCase)) g.DrawLine(small, map(p.Points[0]), map(p.Points[1]));
                    else if (p.Kind == DrawKind.Circle) { var c = map(p.Points[0]); g.DrawEllipse(small, c.X - 2, c.Y - 2, 4, 4); }
                }
        }
    }
}
