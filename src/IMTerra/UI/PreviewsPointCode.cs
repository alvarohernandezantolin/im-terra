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
        // Vistas previas de Códigos y resto de Puntos (spec 055): clasificar (código → nivel), códigos por polilíneas (qué puntos reciben la capa),
        // rotular (las tablas con sus columnas y el reparto) y comparar ficheros (el vector de P1 a P2 y su azimut). Usan PcNote/PcFrame de la 053.

        static readonly CultureInfo PcInv = CultureInfo.InvariantCulture;

        static void ClassifyPreview(Graphics g, Rectangle r, ClassifyOptions o)
        {
            Prepare(g, r);
            int? un = o.UnmatchedLevel();
            float nh = PcNote(g, r, "Cada punto toma el nivel de su código en la BDC (el primero de un código compuesto que esté en ella; sufijos y mayúsculas no cuentan). " +
                (un.HasValue ? "Los que no están en la BDC pasan al nivel " + un.Value + "." : "Los que no están en la BDC se quedan como están."));
            var rows = new[]
            {
                Tuple.Create("BT I", "4", "2", true),
                Tuple.Create("XX,LBD", "0", "2", true),
                Tuple.Create("ARBOL", "3", "1", true),
                Tuple.Create("ZZZ", "4", un.HasValue ? un.Value.ToString(PcInv) : "4", false),
            };
            var P = PcFrame(r, nh, 0, -rows.Length - 0.5, 10, 0.8);
            using (var f = new Font("Segoe UI", 11f, GraphicsUnit.Pixel))
            using (var fb = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                Label(g, P(0.2, 0.4), "Código", PmDim, 0, -6);
                Label(g, P(4.2, 0.4), "Nivel", PmDim, 0, -6);
                for (int i = 0; i < rows.Length; i++)
                {
                    var t = rows[i];
                    double y = -i - 0.4;
                    Dot(g, P(0, y), PmPoint, 3f);
                    g.DrawString(t.Item1, f, new SolidBrush(PmPoint), P(0.2, y + 0.25));
                    bool changes = t.Item2 != t.Item3;
                    g.DrawString(t.Item2 + "  →  " + t.Item3, changes ? fb : f, new SolidBrush(changes ? (t.Item4 ? Color.FromArgb(110, 200, 110) : PmWarn) : PmDim), P(4.2, y + 0.25));
                    g.DrawString(t.Item4 ? "en la BDC" : "no está", f, new SolidBrush(PmDim), P(7.2, y + 0.25));
                }
            }
        }

        static void CodePolyPreview(Graphics g, Rectangle r, CodePolyOptions o)
        {
            Prepare(g, r);
            bool add = o.Mode == AsignacionCodigo.Anadir;
            float nh = PcNote(g, r, "El nombre de la capa de la polilínea (CAMINO) pasa a los puntos a " + o.Tolerance.ToString("0.###", PcInv) +
                " o menos, en planta, de un vértice. Un punto a mitad de tramo no lo recibe. " +
                (add ? "Añadir: se pone al final con «, » si no lo tiene." : "Sustituir: el código pasa a ser la capa."));
            var P = PcFrame(r, nh, -0.5, -1.6, 10.5, 2.6);
            var v = new[] { new PointF(0, 0), new PointF(4, 2), new PointF(10, 0) };
            using (var pen = new Pen(Color.FromArgb(220, 200, 90), 2f))
                for (int i = 0; i + 1 < v.Length; i++) g.DrawLine(pen, P(v[i].X, v[i].Y), P(v[i + 1].X, v[i + 1].Y));
            Label(g, P(1.2, 0.6), "capa CAMINO", Color.FromArgb(220, 200, 90), -10, -22);
            double px = P(1, 0).X - P(0, 0).X;
            using (var pen = new Pen(PmDim, 1f) { DashStyle = DashStyle.Dash })
                foreach (var q in v) { var c = P(q.X, q.Y); float rr = (float)(0.45 * px); g.DrawEllipse(pen, c.X - rr, c.Y - rr, 2 * rr, 2 * rr); }
            // Etiquetas por debajo de la línea (la del punto del vértice alto, por encima) para que no se pisen
            var pts = new[]
            {
                Tuple.Create(0.0, 0.0, "LBD", true, 14f),
                Tuple.Create(4.25, 1.85, "", true, -30f),
                Tuple.Create(7.0, 1.0, "BT", false, -28f),
            };
            foreach (var p in pts)
            {
                var c = P(p.Item1, p.Item2);
                Dot(g, c, p.Item4 ? PmPoint : PmDim, 4f);
                string code = p.Item4 ? (add ? CodeFromPolylines.AddCode(p.Item3, "CAMINO") : "CAMINO") : p.Item3;
                string before = p.Item3.Length == 0 ? "(sin código)" : p.Item3;
                Label(g, c, before + (p.Item4 ? " → " + code : " (no cambia)"), p.Item4 ? PmPoint : PmDim, p.Item1 == 0 ? 2 : p.Item4 ? -20 : 4, p.Item5);
            }
        }

        static void RotulatePreview(Graphics g, Rectangle r, RotulateOptions o)
        {
            Prepare(g, r);
            var fields = o.Fields();
            int rows = o.RowCount, tables = Math.Max(1, o.Tables);
            int lines = rows > 0 ? ListingSplit.LinesFor(rows, tables) : o.Lines;
            string what = rows > 0 ? rows + " puntos en " + tables + (tables == 1 ? " tabla" : " tablas") + " de " + lines + " líneas" : tables + (tables == 1 ? " tabla" : " tablas");
            float nh = PcNote(g, r, fields.Count == 0 ? "Marque al menos un elemento." :
                what + ", ordenados por nombre, en la capa " + (string.IsNullOrWhiteSpace(o.Layer) ? "TOPO-ROTULOS" : o.Layer.Trim()) + ". " +
                (o.NativeTable ? "Tabla del CAD" : "Textos y líneas") + " con título «LISTADO DE PUNTOS» y texto de " + o.TextHeight.ToString("0.##", PcInv) + ".");
            if (fields.Count == 0) return;
            int shown = Math.Min(tables, 2), rowsShown = 6;
            // Nombre y Código más anchos que las coordenadas, para que las cabeceras no se pisen
            var widths = fields.Select(x => x == PointField.Nombre || x == PointField.Codigo ? 2.0 : 1.0).ToArray();
            double gap = 0.4, tw = widths.Sum();
            var P = PcFrame(r, nh, -0.2, -(rowsShown + 2.4), shown * (tw + gap), 0.4);
            float unit = P(1, 0).X - P(0, 0).X;
            using (var pen = new Pen(Color.FromArgb(170, 180, 190), 1f))
            using (var f = new Font("Segoe UI", Math.Max(6f, Math.Min(9f, unit * 0.42f)), GraphicsUnit.Pixel))
            using (var b = new SolidBrush(PmPoint))
            {
                string[] head = fields.Select(x => x == PointField.Nombre ? "Nombre" : x == PointField.X ? "X" : x == PointField.Y ? "Y" : x == PointField.Z ? "Z" : "Código").ToArray();
                for (int t = 0; t < shown; t++)
                {
                    double x0 = t * (tw + gap);
                    var rc = Rect(P(x0, 0), P(x0 + tw, -(rowsShown + 2)));
                    g.DrawRectangle(pen, rc.X, rc.Y, rc.Width, rc.Height);
                    g.DrawLine(pen, P(x0, -1), P(x0 + tw, -1));
                    g.DrawLine(pen, P(x0, -2), P(x0 + tw, -2));
                    g.DrawString("LISTADO DE PUNTOS", f, b, P(x0 + 0.05, -0.25));
                    double cx = x0;
                    for (int c = 0; c < head.Length; c++)
                    {
                        if (c > 0) g.DrawLine(pen, P(cx, -1), P(cx, -(rowsShown + 2)));
                        g.DrawString(head[c], f, b, P(cx + 0.05, -1.2));
                        cx += widths[c];
                    }
                    for (int k = 0; k < rowsShown; k++)
                        using (var dim = new SolidBrush(PmDim)) g.DrawString("·····", f, dim, P(x0 + 0.05, -2.2 - k));
                }
                if (tables > shown) Label(g, P(shown * (tw + gap) - gap / 2, -1), "… " + tables, PmDim, -10, -6);
            }
        }

        static RectangleF Rect(PointF a, PointF b) { return RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)); }

        static void CompareFilesPreview(Graphics g, Rectangle r, CompareFilesOptions o)
        {
            Prepare(g, r);
            float nh = PcNote(g, r, "Formato " + o.Format + ". Los puntos se emparejan por nombre: por cada punto del primer fichero, la diferencia del segundo (dX, dY, dZ), " +
                "las distancias 2D y 3D y el azimut en gon de P1 a P2; al final, los que solo están en uno de los dos.");
            var P = PcFrame(r, nh, -1, -1, 6, 4);
            var a = P(0, 0); var b = P(4, 3);
            using (var pen = new Pen(PmDim, 1f) { DashStyle = DashStyle.Dot })
            {
                g.DrawLine(pen, a, P(0, 3.6));
                g.DrawLine(pen, a, P(4, 0)); g.DrawLine(pen, P(4, 0), b);
            }
            using (var pen = new Pen(PmPoint, 2f) { CustomEndCap = new AdjustableArrowCap(4, 5) }) g.DrawLine(pen, a, b);
            Dot(g, a, Color.FromArgb(170, 180, 190), 4f); Dot(g, b, PmPoint, 4f);
            Label(g, a, "P1 (primer fichero)", Color.FromArgb(170, 180, 190), 6, 4);
            Label(g, b, "P2 (segundo)", PmPoint, 6, -14);
            Label(g, P(3, 0), "dX", PmDim, -6, -16);
            Label(g, P(4, 1.5), "dY", PmDim, 6, -6);
            Label(g, P(0, 3.6), "Norte (0 g)", PmDim, 4, -6);
            Label(g, P(2, 1.5), "azimut " + PointFileCompare.Azimuth(4, 3).ToString("0.0000", PcInv) + " g", PmWarn, 8, -16);
        }
    }
}
