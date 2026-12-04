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
        // Vistas previas de Modificar y localizar puntos (spec 054): escala (el punto a la altura nueva y su tamaño en el papel), incertidumbres (elipse y
        // barra de error), formato (el punto con su símbolo y sus tres textos tal como quedarán), giro 3D (los tres ejes y el sentido positivo) e
        // intercambio de ejes (el ejemplo y una figura en planta). Usan PcNote/PcFrame de la 053: valen para cualquier tamaño del panel.

        static readonly Color PmPoint = Color.FromArgb(0, 200, 220);
        static readonly Color PmDim = Color.FromArgb(90, 100, 112);
        static readonly Color PmWarn = Color.FromArgb(235, 150, 80);

        static Color PmAci(int aci, Color byLayer)
        {
            if (aci <= 0 || aci >= 256) return byLayer;
            return Readable(IMTerra.Cad.CadUtil.AciColor((short)aci));
        }

        /// <summary>Dibuja un punto de IM-Terra con el formato: símbolo y textos de muestra, en coordenadas de «alturas de punto» (1 = altura del texto).</summary>
        static void PmPointStyle(Graphics g, Func<double, double, PointF> P, double scalePx, PointStyle st, string name, string z, string code)
        {
            var pc = PmAci(st.Color, PmPoint);
            var geo = PointSymbol.Geometry(st.Symbol, st.SymbolSize);
            using (var pen = new Pen(pc, 1.6f))
            {
                foreach (var s in geo.Segments) g.DrawLine(pen, P(s[0], s[1]), P(s[2], s[3]));
                foreach (double rr in geo.Circles)
                {
                    var c = P(0, 0); float rp = (float)(rr * scalePx);
                    g.DrawEllipse(pen, c.X - rp, c.Y - rp, 2 * rp, 2 * rp);
                }
            }
            Dot(g, P(0, 0), pc, 1.6f);
            var texts = new[] { Tuple.Create(st.Name, name), Tuple.Create(st.Z, z), Tuple.Create(st.Code, code) };
            foreach (var t in texts)
            {
                var a = t.Item1;
                if (!a.Visible) continue;
                float px = (float)Math.Max(6, Math.Min(60, a.Height * scalePx * 0.95));
                using (var f = new Font("Segoe UI", px, GraphicsUnit.Pixel))
                using (var b = new SolidBrush(PmAci(a.Color, pc)))
                {
                    var at = P(a.DX, a.DY);
                    var sz = g.MeasureString(t.Item2, f);
                    float w = sz.Width * (float)a.Width;
                    float x0 = a.Justify == AttrJustify.Izquierda ? 0 : a.Justify == AttrJustify.Centro ? -w / 2 : -w;
                    var state = g.Save();
                    g.TranslateTransform(at.X, at.Y);
                    g.RotateTransform(-(float)(a.Angle * 0.9)); // gon → grados, antihorario
                    g.ScaleTransform((float)a.Width, 1);
                    g.DrawString(t.Item2, f, b, x0 / (float)a.Width, -sz.Height * 0.8f);
                    g.Restore(state);
                }
            }
        }

        static void ScaleEditPreview(Graphics g, Rectangle r, ScaleEditOptions o)
        {
            Prepare(g, r);
            double mm = o.Height * 1000.0 / Math.Max(1, o.ScaleValue);
            float nh = PcNote(g, r, "Altura " + o.Height.ToString("0.###", CultureInfo.InvariantCulture) + " en el dibujo = " + mm.ToString("0.##", CultureInfo.InvariantCulture) +
                " mm en el plano a 1:" + o.ScaleValue.ToString("0", CultureInfo.InvariantCulture) + ". Se escala el punto entero (símbolo, textos y su colocación)" +
                (o.ModifyBlocks ? " y el bloque que coincide con él (verde)" + (o.SkipTwoThreePoint ? ", salvo los girados o de dos y tres puntos." : ".") : "."));
            // Arriba, el punto de referencia con altura 0,5 (gris); debajo, el punto con la altura nueva, a la misma escala de dibujo
            // en metros del dibujo: el punto (con sus textos) ocupa de −1,5 h a 5 h en X y de −2,6 h a 1,5 h en Y
            const double h0 = 0.5;
            double h = Math.Max(0.05, Math.Min(10, o.Height)), big = Math.Max(h, h0);
            double yRef = 0, yNew = -2.6 * h0 - 1.5 * h - 0.6 * big;
            var P = PcFrame(r, nh, -1.6 * big, yNew - 2.7 * h, 5.2 * big, yRef + 1.6 * h0);
            double px = P(1, 0).X - P(0, 0).X;
            var gray = PointStyle.Default(); gray.Color = 8; gray.Name.Color = gray.Z.Color = gray.Code.Color = 8;
            PmPointStyle(g, (x, y) => P(x * h0, yRef + y * h0), px * h0, gray, "27", "1234.56", "ARBOL");
            Label(g, P(-1.5 * big, yRef), "0.5", Color.FromArgb(140, 150, 160), -4, -6);
            double k = h; // el nuevo, a la misma escala de dibujo
            Label(g, P(-1.5 * big, yNew), h.ToString("0.###", CultureInfo.InvariantCulture), PmPoint, -4, -6);
            Func<double, double, PointF> Q = (x, y) => P(x * k, yNew + y * k);
            if (o.ModifyBlocks)
                using (var pen = new Pen(Color.FromArgb(110, 200, 110), 1.6f))
                {
                    var c = Q(0, 0); float rp = (float)(1.4 * k * px);
                    g.DrawEllipse(pen, c.X - rp, c.Y - rp, 2 * rp, 2 * rp);
                }
            PmPointStyle(g, Q, px * k, PointStyle.Default(), "27", "1234.56", "ARBOL");
        }

        static void UncertaintyPreview(Graphics g, Rectangle r, UncertaintyOptions o)
        {
            Prepare(g, r);
            string txt = o.Action == AccionIncertidumbre.Eliminar
                ? "Se quitan las incertidumbres de los puntos elegidos (se pide confirmación)."
                : "X " + o.X.ToString("0.000", CultureInfo.InvariantCulture) + " · Y " + o.Y.ToString("0.000", CultureInfo.InvariantCulture) + " · Z " + o.Z.ToString("0.000", CultureInfo.InvariantCulture) +
                  " m. " + (o.Overwrite ? "También cambian los puntos que ya tienen." : "Los puntos que ya tienen se quedan como están.") + " Se guardan en el punto (datos ITCP_INC).";
            float nh = PcNote(g, r, txt);
            var P = PcFrame(r, nh, -1.2, -1.2, 1.8, 1.2);
            var c = P(0, 0);
            if (o.Action == AccionIncertidumbre.Asignar)
            {
                double m = Math.Max(1e-6, Math.Max(o.X, Math.Max(o.Y, o.Z)));
                float sx = P(o.X / m, 0).X - c.X, sy = c.Y - P(0, o.Y / m).Y, sz = c.Y - P(0, o.Z / m).Y;
                using (var pen = new Pen(PmPoint, 1.6f) { DashStyle = DashStyle.Dash }) g.DrawEllipse(pen, c.X - sx, c.Y - sy, 2 * sx, 2 * sy);
                var zx = P(1.4, 0).X;
                using (var pen = new Pen(PmWarn, 2f)) { g.DrawLine(pen, zx, c.Y - sz, zx, c.Y + sz); g.DrawLine(pen, zx - 5, c.Y - sz, zx + 5, c.Y - sz); g.DrawLine(pen, zx - 5, c.Y + sz, zx + 5, c.Y + sz); }
                Label(g, new PointF(c.X + sx, c.Y), "±X", PmPoint, 4, -6);
                Label(g, new PointF(c.X, c.Y - sy), "±Y", PmPoint, 4, -16);
                Label(g, new PointF(zx, c.Y - sz), "±Z", PmWarn, 6, -6);
            }
            else
                using (var pen = new Pen(PmDim, 1.6f) { DashStyle = DashStyle.Dot }) g.DrawEllipse(pen, c.X - 40, c.Y - 30, 80, 60);
            Dot(g, c, PmPoint, 4f);
        }

        static void PointStylePreview(Graphics g, Rectangle r, PointStyleSettings o)
        {
            Prepare(g, r);
            var st = o.ToStyle();
            string err = st.Validate();
            float nh = PcNote(g, r, err ?? ("Símbolo «" + PointSymbol.Describe(st.Symbol) + "» de " + st.SymbolSize.ToString("0.##", CultureInfo.InvariantCulture) +
                " (cambia en todos los puntos del dibujo). " + (st.Draw3D ? "Punto a su cota." : "Punto en Z = 0.") + " Las posiciones van en alturas de texto desde el punto."));
            var xs = new List<double> { -1, 1 }; var ys = new List<double> { -1, 1 };
            foreach (var a in new[] { st.Name, st.Z, st.Code }.Where(a => a.Visible))
            {
                double w = 4.5 * a.Height * a.Width;
                xs.Add(a.DX - (a.Justify == AttrJustify.Izquierda ? 0 : a.Justify == AttrJustify.Centro ? w / 2 : w));
                xs.Add(a.DX + (a.Justify == AttrJustify.Izquierda ? w : a.Justify == AttrJustify.Centro ? w / 2 : 0));
                ys.Add(a.DY - 0.3 * a.Height); ys.Add(a.DY + a.Height);
            }
            double x0 = xs.Min() - 0.5, x1 = xs.Max() + 0.5, y0 = ys.Min() - 0.5, y1 = ys.Max() + 0.5;
            var P = PcFrame(r, nh, x0, y0, x1, y1);
            double px = P(1, 0).X - P(0, 0).X;
            using (var pen = new Pen(Color.FromArgb(60, 70, 80), 1f) { DashStyle = DashStyle.Dot })
            {
                g.DrawLine(pen, P(x0, 0), P(x1, 0));
                g.DrawLine(pen, P(0, y0), P(0, y1));
            }
            PmPointStyle(g, P, px, st, "27", st.Decimals <= 0 ? "1235" : (1234.5678).ToString("F" + Math.Min(8, st.Decimals), CultureInfo.InvariantCulture), "ARBOL");
        }

        static void Rotate3DPreview(Graphics g, Rectangle r, Rotate3DOptions o)
        {
            Prepare(g, r);
            float nh = PcNote(g, r, o.Angle.ToString("0.####", CultureInfo.InvariantCulture) + " gon alrededor del eje " + o.Axis + " por " +
                (string.IsNullOrWhiteSpace(o.OriginPoint) ? "(" + F2(o.OriginX) + ", " + F2(o.OriginY) + ", " + F2(o.OriginZ) + ")" : "el punto " + o.OriginPoint.Trim()) +
                ". Regla de la mano derecha: positivo antihorario visto desde la punta del eje (en Z, al revés que «Girar puntos»).");
            var P = PcFrame(r, nh, -1.6, -1.3, 1.9, 1.6);
            // Proyección oblicua: X a la derecha, Y hacia el fondo, Z arriba
            Func<double, double, double, PointF> W = (x, y, z) => P(x + 0.5 * y, z + 0.35 * y);
            var axes = new[] { Tuple.Create("X", 1.0, 0.0, 0.0), Tuple.Create("Y", 0.0, 1.0, 0.0), Tuple.Create("Z", 0.0, 0.0, 1.0) };
            foreach (var a in axes)
            {
                bool sel = a.Item1 == o.Axis.ToString();
                using (var pen = new Pen(sel ? PmWarn : PmDim, sel ? 2.6f : 1.4f) { EndCap = LineCap.ArrowAnchor })
                    g.DrawLine(pen, W(0, 0, 0), W(a.Item2 * 1.2, a.Item3 * 1.2, a.Item4 * 1.2));
                Label(g, W(a.Item2 * 1.25, a.Item3 * 1.25, a.Item4 * 1.25), a.Item1, sel ? PmWarn : PmDim, 2, -8);
            }
            // Flecha circular del sentido positivo en el plano perpendicular al eje
            var pts = new List<PointF>();
            double sign = o.Angle < 0 ? -1 : 1;
            for (int i = 0; i <= 24; i++)
            {
                double t = sign * i / 24.0 * 1.5 * Math.PI, c = 0.3 * Math.Cos(t), s = 0.3 * Math.Sin(t);
                pts.Add(o.Axis == EjeGiro.X ? W(0.85, c, s) : o.Axis == EjeGiro.Y ? W(s, 0.85, c) : W(c, s, 0.85));
            }
            using (var pen = new Pen(PmPoint, 2f) { EndCap = LineCap.ArrowAnchor }) g.DrawLines(pen, pts.ToArray());
            Dot(g, W(0, 0, 0), PmPoint, 3.5f);
        }

        static void AxisSwapPreview(Graphics g, Rectangle r, AxisSwapOptions o)
        {
            Prepare(g, r);
            var op = o.ToOp();
            var warn = op.Warnings();
            string extra = o is AxisSwapFileOptions fo
                ? " Entrada " + fo.InputFormat + ", salida " + fo.OutputFormat + " con " + fo.Decimals + " decimales (con nombre y código)."
                : " En la misma polilínea" + (op.KeepsPlan ? (op.MirrorsPlan ? "; la planta queda simétrica y los arcos cambian de sentido." : "; la planta gira y los arcos se conservan.") : "; cambia de plano: los arcos pasan a tramos rectos y, si las cotas dejan de ser iguales, se sustituye por una 3D.");
            float nh = PcNote(g, r, (warn.Count > 0 ? string.Join(" ", warn) + " " : "") + extra.Trim());
            using (var f = new Font("Segoe UI", 13f, FontStyle.Bold))
            using (var b = new SolidBrush(warn.Count > 0 ? PmWarn : PmPoint))
                g.DrawString(op.Example(), f, b, r.Left + 12, r.Top + 10);
            // Una «L» en planta (vértices con Z = 0, 1, 2) antes (gris) y después (color), si el resultado sigue en planta
            var src = new[] { new XYZ(0, 0, 0), new XYZ(3, 0, 1), new XYZ(3, 1.5, 2) };
            var dst = src.Select(p => op.Apply(p)).ToArray();
            var all = src.Concat(dst).ToList();
            var P = PcFrame(new Rectangle(r.Left, r.Top + 30, r.Width, r.Height - 30), nh, all.Min(p => p.X) - 0.5, all.Min(p => p.Y) - 0.5, all.Max(p => p.X) + 0.5, all.Max(p => p.Y) + 0.5);
            using (var pen = new Pen(PmDim, 1.6f) { DashStyle = DashStyle.Dash }) g.DrawLines(pen, src.Select(p => P(p.X, p.Y)).ToArray());
            using (var pen = new Pen(PmPoint, 2.2f)) g.DrawLines(pen, dst.Select(p => P(p.X, p.Y)).ToArray());
            Label(g, P(src[2].X, src[2].Y), "antes", PmDim, 4, -6);
            Label(g, P(dst[2].X, dst[2].Y), "después", PmPoint, 4, -6);
        }
    }
}
