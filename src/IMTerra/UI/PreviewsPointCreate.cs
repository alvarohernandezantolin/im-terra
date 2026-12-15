using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vistas previas de Crear Puntos (spec 053): un eje recto de muestra de 50 m hacia el este con cinco perfiles o un longitudinal, y un punto
        // con sus tres atributos. Muestran el rango de PK, el nivel, el código, los perfiles en planta, el contorno y las capas de los textos.
        // El dibujo se centra en el hueco que deja la nota, que mide su propia altura: valen para cualquier tamaño del panel.

        static readonly Color PcAxis = Color.FromArgb(255, 205, 80);
        static readonly Color PcIn = Color.FromArgb(0, 200, 220);
        static readonly Color PcOut = Color.FromArgb(90, 100, 112);

        static bool PcInRange(double pk, double a, double b) { return pk >= a - 1e-6 && (b <= 0 || pk <= b + 1e-6); }

        /// <summary>Escribe la nota al pie con la altura que necesite y devuelve el alto ocupado.</summary>
        static float PcNote(Graphics g, Rectangle r, string text)
        {
            using (var f = new Font("Segoe UI", 8f))
            using (var b = new SolidBrush(Color.FromArgb(150, 165, 180)))
            {
                float w = r.Width - 16;
                float h = (float)Math.Ceiling(g.MeasureString(text, f, (int)w).Height) + 2;
                g.DrawString(text, f, b, new RectangleF(r.X + 8, r.Bottom - h - 6, w, h));
                return h + 10;
            }
        }

        /// <summary>Marco que lleva el rectángulo de mundo [x0, x1] × [y0, y1] al centro del hueco libre sobre la nota.</summary>
        static Func<double, double, PointF> PcFrame(Rectangle r, float noteHeight, double x0, double y0, double x1, double y1)
        {
            float mx = r.Left + 20, my = r.Top + 24, pw = r.Width - 40, ph = Math.Max(40, r.Height - noteHeight - 40);
            float s = (float)Math.Min(pw / (x1 - x0), ph / (y1 - y0));
            float cx = mx + pw / 2, cy = my + ph / 2;
            double wx = (x0 + x1) / 2, wy = (y0 + y1) / 2;
            return (x, y) => new PointF(cx + (float)(x - wx) * s, cy - (float)(y - wy) * s);
        }

        static void CrossPointsPreview(Graphics g, Rectangle r, CrossPointsSettings o)
        {
            Prepare(g, r);
            double a = Math.Min(o.PkStart, o.PkEnd > 0 ? o.PkEnd : double.MaxValue), b = o.PkEnd > 0 ? Math.Max(o.PkStart, o.PkEnd) : 0;
            var pks = new[] { 5.0, 15, 25, 35, 45 };
            var offs = new[] { -9.0, -4, 0, 3.5, 8 };
            int made = pks.Count(pk => PcInRange(pk, a, b)) * offs.Length;
            float nh = PcNote(g, r, made + " puntos de nivel " + (int)o.Level + ", código " + (o.AssignCodes ? "del vértice" : "«P.K.:…»") + "; los nombres siguen las filas del .TRA." +
                (o.DrawProfiles ? " Perfiles en PERTRAN-TRANS." : "") + (o.DrawContour ? " Contorno (rojo) en ROT-CONTORNO." : "") + " Ejemplo: eje de 50 m.");
            var P = PcFrame(r, nh, -6, -11, 56, 13);
            using (var pen = new Pen(PcAxis, 2f)) g.DrawLine(pen, P(0, 0), P(50, 0));
            Label(g, P(0, 0), "PK 0", PcAxis, -10, 4); Label(g, P(50, 0), "PK 50", PcAxis, -14, 4);
            var plans = new List<List<XYZ>>();
            int n = 1;
            foreach (double pk in pks)
            {
                bool inR = PcInRange(pk, a, b);
                var plan = offs.Select(d => new XYZ(pk, -d, 100)).ToList(); // a la derecha del avance hacia el este = al sur
                if (inR) plans.Add(plan);
                if (inR && o.DrawProfiles) using (var pen = new Pen(Color.FromArgb(200, 200, 200), 1.2f)) g.DrawLines(pen, plan.Select(p => P(p.X, p.Y)).ToArray());
                foreach (var p in plan)
                {
                    Dot(g, P(p.X, p.Y), inR ? PcIn : PcOut, inR ? 3f : 2f);
                    if (inR && pk == pks.First(x => PcInRange(x, a, b))) Label(g, P(p.X, p.Y), n.ToString(), PcIn, 4, -6);
                    n++;
                }
                // Rótulos en dos alturas alternas: en un panel estrecho no se tocan.
                int k = Array.IndexOf(pks, pk);
                Label(g, P(pk, 10), inR ? (o.AssignCodes ? RefProgram.Code : PointConvert.PkCode(pk)) : "fuera", inR ? PcIn : PcOut, -18, k % 2 == 0 ? -14 : -26);
            }
            if (o.DrawContour && plans.Count >= 2)
            {
                var c = PointConvert.Contour(plans);
                using (var pen = new Pen(Color.FromArgb(235, 90, 80), 1.4f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                    g.DrawPolygon(pen, c.Select(p => P(p.X, p.Y)).ToArray());
            }
        }

        static void ProfilePointsPreview(Graphics g, Rectangle r, ProfilePointsSettings o)
        {
            Prepare(g, r);
            double a = Math.Min(o.PkStart, o.PkEnd > 0 ? o.PkEnd : double.MaxValue), b = o.PkEnd > 0 ? Math.Max(o.PkStart, o.PkEnd) : 0;
            var lon = new[] { 0.0, 6.5, 14, 22.3, 31, 39.6, 50, 50.6 };
            var z = new[] { 101.2, 101.8, 102.5, 102.1, 101.4, 100.9, 100.4, 100.3 };
            int made = lon.Count(l => l <= 50.001 && PcInRange(l, a, b));
            float nh = PcNote(g, r, made + " puntos sobre el eje, de nivel " + (int)o.Level + ", con la cota y el código de cada vértice del .LON. Un vértice a más de 1 mm del final del eje no da punto.");
            var P = PcFrame(r, nh, -6, -6, 58, 6);
            using (var pen = new Pen(PcAxis, 2f)) g.DrawLine(pen, P(0, 0), P(50, 0));
            int n = 1;
            for (int i = 0; i < lon.Length; i++)
            {
                bool inR = PcInRange(lon[i], a, b);
                bool onAxis = lon[i] <= 50.001;
                var c = P(Math.Min(lon[i], 52), 0);
                Dot(g, c, inR && onAxis ? PcIn : PcOut, inR && onAxis ? 3.5f : 2.5f);
                if (inR && onAxis) Label(g, c, n + "  z" + F2(z[i]), PcIn, -6, -22 - (i % 2) * 12);
                else if (!onAxis) Label(g, c, "fuera del eje", PcOut, -52, 8);
                if (inR) n++;
            }
        }

        static void AttrTextPreview(Graphics g, Rectangle r, AttrTextSettings o)
        {
            Prepare(g, r);
            var core = new AttributeTextOptions { PointLayer = o.PointLayer, NameLayer = o.NameLayer, ZLayer = o.ZLayer, CodeLayer = o.CodeLayer };
            Func<string, Color> col = l => Readable(IMTerra.Cad.CadUtil.AciColor(AttributeText.LayerColor(core, l)));
            float nh = PcNote(g, r, "Cada atributo visible pasa a un texto con su posición, altura y estilo; el punto, a un punto simple. " +
                (o.ErasePoints ? "Los puntos de IM-Terra se borran." : "Los puntos de IM-Terra se conservan."));
            // Leyenda de capas arriba a la izquierda; el punto con sus textos, centrado en el hueco que queda debajo.
            var legend = new[] { Tuple.Create("punto → ", o.PointLayer), Tuple.Create("nombre → ", o.NameLayer), Tuple.Create("cota → ", o.ZLayer), Tuple.Create("código → ", o.CodeLayer) };
            for (int i = 0; i < legend.Length; i++) Label(g, new PointF(r.Left + 10, r.Top + 12 + i * 14), legend[i].Item1 + legend[i].Item2, col(legend[i].Item2), 0, 0);
            float top = r.Top + 12 + legend.Length * 14, bottom = r.Bottom - nh;
            var p = new PointF(r.Left + r.Width / 2f - 20, (top + bottom) / 2f);
            Dot(g, p, col(o.PointLayer), 4f);
            using (var f = new Font("Segoe UI", 11f))
            {
                using (var b = new SolidBrush(col(o.NameLayer))) g.DrawString("1027", f, b, p.X - 44, p.Y - 30);
                using (var b = new SolidBrush(col(o.ZLayer))) g.DrawString("1234.05", f, b, p.X + 10, p.Y - 8);
                using (var b = new SolidBrush(col(o.CodeLayer))) g.DrawString("ARBOL", f, b, p.X + 10, p.Y + 12);
            }
        }
    }
}
