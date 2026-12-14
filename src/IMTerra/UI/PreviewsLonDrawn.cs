using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vista previa de las órdenes sobre el perfil dibujado (spec 064b): el terreno de muestra de la 063 (GrTerrainPk/GrTerrainZ, con GtMap) y lo que
        // añade cada orden con los valores del cuadro.

        static void LdText(Graphics g, string text, PointF at, Color c, float size = 7.5f, bool vertical = false)
        {
            using (var f = new Font("Segoe UI", size)) using (var b = new SolidBrush(c))
            {
                if (!vertical) { g.DrawString(text, f, b, at); return; }
                var st = g.Save();
                g.TranslateTransform(at.X, at.Y);
                g.RotateTransform(-90);
                g.DrawString(text, f, b, 0, 0);
                g.Restore(st);
            }
        }

        static double LdTerrain(double pk)
        {
            for (int i = 1; i < GrTerrainPk.Length; i++)
                if (pk <= GrTerrainPk[i]) return GrTerrainZ[i - 1] + (GrTerrainZ[i] - GrTerrainZ[i - 1]) * (pk - GrTerrainPk[i - 1]) / (GrTerrainPk[i] - GrTerrainPk[i - 1]);
            return GrTerrainZ[GrTerrainZ.Length - 1];
        }

        static void LonDrawnPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var gray = Color.FromArgb(120, 200, 120); var gold = Color.Gold; var blue = Color.FromArgb(80, 160, 240); var red = Color.FromArgb(235, 70, 70);
            using (var pen = new Pen(gray, 1.6f)) g.DrawLines(pen, Enumerable.Range(0, GrTerrainPk.Length).Select(i => GtMap(r, GrTerrainPk[i], GrTerrainZ[i])).ToArray());
            var info = new List<string>(); string note = "";
            if (opt is LonIncorporaOptions inc)
            {
                using (var pen = new Pen(inc.Color > 0 ? red : Color.White, 1.6f) { DashStyle = DashStyle.Dash })
                    g.DrawLines(pen, Enumerable.Range(0, GrTerrainPk.Length).Select(i => GtMap(r, GrTerrainPk[i], GrTerrainZ[i] + 0.8)).ToArray());
                var y = GtMap(r, 0, 96.6).Y;
                LdText(g, inc.RowName, new PointF(r.Left + 25, y), Color.White);
                for (int i = 0; i < GrTerrainPk.Length; i += 2) LdText(g, (GrTerrainZ[i] + 0.8).ToString("0.000"), new PointF(GtMap(r, GrTerrainPk[i], 0).X - 4, y + 2), gold, 6.5f, true);
                info.Add("Capa " + inc.Layer + "; fila «" + inc.RowName + "» bajo la guitarra");
                note = "El .LON incorporado se dibuja con el marco del perfil y añade una fila de cotas a la guitarra.";
            }
            else if (opt is LonProjectPointsOptions pp)
            {
                var pts = new[] { new { Pk = 40.0, Z = 101.0, N = "101", D = -1.2, C = "R1" }, new { Pk = 130.0, Z = 103.6, N = "102", D = 0.8, C = "R2" }, new { Pk = 230.0, Z = 96.5, N = "103", D = 2.4, C = "R3" } };
                int drawn = 0;
                foreach (var p in pts)
                {
                    bool ext = p.Z < 97;
                    if (pp.IgnoreExterior && ext) continue;
                    drawn++;
                    var a = GtMap(r, p.Pk, p.Z); var t = new PointF(a.X + 10, a.Y - 30);
                    g.DrawLine(Pens.Gold, a, t);
                    if (pp.Representation == RepresentacionPuntos.Bloques) g.FillRectangle(Brushes.Gold, a.X - 3, a.Y - 3, 6, 6); else g.FillEllipse(Brushes.Gold, a.X - 2, a.Y - 2, 4, 4);
                    var lines = new List<string>();
                    if (pp.Number) lines.Add(p.N);
                    if (pp.Offset) lines.Add("D:" + p.D.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
                    if (pp.Code) lines.Add(p.C);
                    if (pp.Elevation) lines.Add("Z:" + p.Z.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
                    for (int i = 0; i < lines.Count; i++) LdText(g, lines[i], new PointF(t.X, t.Y - 12 * (lines.Count - i)), Color.White, 6.5f + (float)Math.Min(2, pp.TextHeight));
                }
                info.Add(drawn + " de 3 puntos dibujados" + (pp.IgnoreExterior ? " (el exterior, por debajo del plano, se ignora)" : ""));
                note = "Cada punto se proyecta sobre el eje: PK, desplazamiento y su cota; la marca va en (PK, cota).";
            }
            else if (opt is LonProjectPolylineOptions pl)
            {
                var v = new[] { new[] { 60.0, 103.5 }, new[] { 110.0, 104.2 }, new[] { 170.0, 103.9 }, new[] { 230.0, 101.5 } };
                using (var pen = new Pen(blue, 2f)) g.DrawLines(pen, v.Select(q => GtMap(r, q[0], q[1])).ToArray());
                info.Add(pl.Mode == SeleccionPolilineas.PorCapas ? "Polilíneas 3D de las capas: " + pl.Layers : "Polilíneas 3D designadas");
                info.Add("Capa de la proyectada: <capa de la polilínea>" + pl.Suffix);
                note = "Cada vértice de la polilínea 3D va en su PK sobre el eje y su cota.";
            }
            else if (opt is LonPlanPointsOptions pn)
            {
                foreach (var pk in new[] { 70.0, 210.0 })
                {
                    var a = GtMap(r, pk, LdTerrain(pk));
                    float rr = (float)Math.Max(3, Math.Min(10, pn.Radius * 30));
                    using (var pen = new Pen(Color.White, 1.5f)) g.DrawEllipse(pen, a.X - rr, a.Y - rr, 2 * rr, 2 * rr);
                }
                info.Add("Círculo en el perfil (" + pn.ProfileLayer + ") y " + (string.IsNullOrWhiteSpace(pn.Block) ? "círculo" : "bloque " + pn.Block + " a " + (pn.Scale / 1000).ToString("0.###")) + " en planta (" + pn.PlanLayer + ")");
                note = "En planta, en X, Y del eje en el PK del punto y con su cota; al final, el listado P.K., RET, X, Y, Z.";
            }
            else if (opt is LonToPlanOptions tp)
            {
                info.Add("Polilínea 3D con un vértice por vértice del perfil, en el eje y con su cota");
                info.Add("Capa: " + (string.IsNullOrWhiteSpace(tp.Layer) ? "la actual" : tp.Layer));
                note = "El perfil pasa a planta sobre el eje.";
            }
            else if (opt is LonLabelOptions lb)
            {
                foreach (var pk in new[] { 90.0, 200.0 })
                {
                    double z = LdTerrain(pk) + 1.2;
                    var a = GtMap(r, pk, z);
                    g.FillEllipse(Brushes.Gold, a.X - 2, a.Y - 2, 4, 4);
                    var t = ProfileTools.LabelTexts(new ProfileFrame { OriginX = 0, OriginY = 0, Datum = 0, Exaggeration = 1, Pk0 = 0 }, pk, z,
                        new ProfileLabelOptions { Pk = lb.Pk, Elevation = lb.Elevation, Prefix = lb.Prefix, Decimals = lb.Decimals });
                    for (int i = 0; i < t.Count; i++)
                        LdText(g, t[i], lb.Vertical ? new PointF(a.X - 14 * i, a.Y - 4) : new PointF(a.X + 5, a.Y - 14 + 13 * i), Color.White, 6.5f + (float)Math.Min(2, lb.TextHeight), lb.Vertical);
                }
                info.Add("PK y cota del punto designado, " + lb.Decimals + " decimales" + (lb.Prefix ? ", con prefijo" : ""));
                note = "La cota es la del punto designado (no la del terreno), como el programa de referencia.";
            }
            else if (opt is LonBlockOptions bk)
            {
                double pk = 150, zt = LdTerrain(pk);
                var a = GtMap(r, pk, zt + Math.Max(-3, Math.Min(4, bk.Height)));
                var t = GtMap(r, pk, zt);
                using (var pen = new Pen(gold, 1f) { DashStyle = DashStyle.Dot }) g.DrawLine(pen, t, a);
                g.FillPolygon(Brushes.ForestGreen, new[] { new PointF(a.X, a.Y - 18 * (float)bk.WidthFactor), new PointF(a.X - 8 * (float)bk.WidthFactor, a.Y), new PointF(a.X + 8 * (float)bk.WidthFactor, a.Y) });
                if (!string.IsNullOrWhiteSpace(bk.Text)) LdText(g, bk.Text, new PointF(a.X - 6, a.Y + 40), Color.White, 7f, true);
                info.Add("Bloque " + (string.IsNullOrWhiteSpace(bk.Block) ? "(círculo)" : bk.Block) + " a " + bk.Height.ToString("0.###") + " m sobre el terreno");
                note = "El bloque va en el PK designado, a la cota del terreno más la altura; el texto, vertical, debajo.";
            }
            else if (opt is LonTextOptions tx)
            {
                var a = GtMap(r, 60, 105); var b = GtMap(r, 240, 105);
                g.DrawLine(Pens.Gray, a, new PointF(a.X, a.Y + 6)); g.DrawLine(Pens.Gray, b, new PointF(b.X, b.Y + 6));
                var lines = new[] { tx.Line1, tx.Line2, tx.Line3, tx.Line4 }.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
                if (lines.Count == 0) lines.Add("(texto)");
                for (int i = 0; i < lines.Count; i++)
                {
                    using (var f = new Font("Segoe UI", 7f + (float)Math.Min(3, tx.Height)))
                    {
                        float w = g.MeasureString(lines[i], f).Width;
                        float x = tx.Justification == JustificacionTextoPerfil.Izquierda ? a.X : tx.Justification == JustificacionTextoPerfil.Derecha ? b.X - w : (a.X + b.X - w) / 2;
                        g.DrawString(lines[i], f, Brushes.White, x, a.Y - 10 + 16 * i);
                    }
                }
                info.Add(lines.Count + " líneas, " + tx.Justification + ", altura " + tx.Height.ToString("0.###"));
                note = "Texto de varias líneas entre los dos puntos, con su anchura.";
            }
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }
    }
}
