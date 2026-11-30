using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vistas previas de la spec 047: una sección tipo del talud entre superficies (terreno, superficie límite y taludes calculados con la
        // misma regla que la orden: la límite, sin bajar del talud descendente ni subir del ascendente) y la sección de un hueco relleno a cota.

        static void SlopeToSurfacePreview(Graphics g, Rectangle r, SlopeToSurfaceCadOptions o)
        {
            Prepare(g, r);
            var inv = CultureInfo.InvariantCulture;
            bool outward = o.Direction == TaludHacia.Exterior;
            const double xMin = -40, xMax = 40, zMin = -16, zMax = 14, xa = -17, xb = 17;
            var area = new RectangleF(r.Left + 10, r.Top + 30, r.Width - 20, Math.Max(100, r.Height - 40));
            Func<double, double, PointF> p = (x, z) => new PointF(area.Left + (float)((x - xMin) / (xMax - xMin)) * area.Width,
                area.Bottom - (float)((Math.Max(zMin, Math.Min(zMax, z)) - zMin) / (zMax - zMin)) * area.Height);
            Func<double, double> ground = x => 0.04 * x + 1.2 * Math.Sin(x / 11.0);
            Func<double, double> limit = x => 0.3 * x - 1;          // por debajo del terreno a la izquierda y por encima a la derecha
            double sd = Math.Max(0.01, o.DownSlope), su = Math.Max(0.01, o.UpSlope);
            Func<double, double> result = x =>
            {
                bool inside = x > xa && x < xb;
                if (inside == outward) return ground(x);
                double rd, ru;
                if (inside)
                {
                    rd = Math.Max(ground(xa) - (x - xa) / sd, ground(xb) - (xb - x) / sd);
                    ru = Math.Min(ground(xa) + (x - xa) / su, ground(xb) + (xb - x) / su);
                }
                else
                {
                    double at = x <= xa ? xa : xb, d = Math.Abs(x - at);
                    rd = ground(at) - d / sd; ru = ground(at) + d / su;
                }
                return rd > ru ? (rd + ru) / 2 : Math.Min(Math.Max(limit(x), rd), ru);
            };
            var xs = Enumerable.Range(0, 321).Select(i => xMin + i * (xMax - xMin) / 320.0).ToList();
            using (var pen = new Pen(Color.FromArgb(150, 165, 180), 1.2f) { DashStyle = DashStyle.Dash }) g.DrawLines(pen, xs.Select(x => p(x, ground(x))).ToArray());
            using (var pen = new Pen(Color.FromArgb(120, 170, 240), 1.2f) { DashStyle = DashStyle.Dot }) g.DrawLines(pen, xs.Select(x => p(x, limit(x))).ToArray());
            using (var pen = new Pen(Color.FromArgb(240, 170, 60), 2.2f)) g.DrawLines(pen, xs.Select(x => p(x, result(x))).ToArray());
            var contact = LayerColor("SUP-CONTACTOS", Color.FromArgb(230, 90, 90));
            foreach (double x in new[] { xa, xb })
            {
                var q = p(x, ground(x));
                using (var b = new SolidBrush(contact)) g.FillEllipse(b, q.X - 4, q.Y - 4, 8, 8);
            }
            Tag(g, p(xa, 0).X, p(xa, ground(xa)).Y - 18, "polilínea (contacto)", contact);
            Tag(g, p(-30, 0).X, p(-30, ground(-30)).Y - 12, "terreno", Color.FromArgb(185, 200, 215));
            Tag(g, p(31, 0).X, p(31, limit(31)).Y - 12, "superficie límite", Color.FromArgb(150, 195, 250));
            List<Core.SlopePair> per = null; string perError = null;
            try { per = Cad.EarthworksService.ParsePerSide(o.PerSide, 99); } catch (FormatException ex) { perError = ex.Message; }
            Info(g, r, true,
                (outward ? "Hacia el exterior: dentro no cambia" : "Hacia el interior: fuera no cambia") + " · naranja = superficie nueva",
                "Descendente " + o.DownSlope.ToString("0.###", inv) + " · ascendente " + o.UpSlope.ToString("0.###", inv) + " (horizontal/vertical)",
                perError ?? (per != null && per.Any(s => s != null) ? "Con taludes distintos en " + per.Count(s => s != null) + " lado(s)" : "El mismo talud en todos los lados"),
                outward ? "No se sale del terreno; si el talud no llega a la límite, no se crea" : "Si la límite no cubre la zona, no se crea",
                "Límite: " + (!string.IsNullOrWhiteSpace(o.LimitFile) ? System.IO.Path.GetFileName(o.LimitFile) : !string.IsNullOrWhiteSpace(o.LimitName) ? "«" + o.LimitName + "» del conjunto" : "se pedirá el fichero"),
                "Volúmenes: " + (o.Method == MetodoCubicacion.Mallas ? "mallas de " + M(o.CellSize) + " m" : "TIN exacto") + (outward ? " (solo talud y total)" : ""),
                (o.Draw ? "Dibuja los contornos" : "Sin dibujo") + (o.AddToSet ? " · al conjunto" : "") + (o.MakeCurrent ? " · pasa a ser la actual" : ""));
        }

        static void PondFillPreview(Graphics g, Rectangle r, PondFillCadOptions o)
        {
            Prepare(g, r);
            const double xMin = 0, xMax = 100, level = 6;
            var area = new RectangleF(r.Left + 10, r.Top + 24, r.Width - 20, Math.Max(100, r.Height - 40));
            Func<double, double, PointF> p = (x, z) => new PointF(area.Left + (float)((x - xMin) / (xMax - xMin)) * area.Width, area.Bottom - (float)(z / 14.0) * area.Height);
            // un hueco entre dos crestas, con un resalte (isla) que asoma
            Func<double, double> ground = x => 10 - 8 * Math.Exp(-Math.Pow((x - 50) / 24.0, 4)) + 7.5 * Math.Exp(-Math.Pow((x - 61) / 4.0, 2));
            var xs = Enumerable.Range(0, 401).Select(i => xMin + i * (xMax - xMin) / 400.0).ToList();
            var shore = LayerColor("SUP-EXPLANADA", Color.FromArgb(0, 220, 120));
            var run = new List<double>();
            Action flush = () =>
            {
                if (run.Count < 2) { run.Clear(); return; }
                var poly = run.Select(x => p(x, ground(x))).ToList();
                poly.Add(p(run[run.Count - 1], level)); poly.Add(p(run[0], level));
                using (var b = new SolidBrush(Color.FromArgb(110, 60, 140, 230))) g.FillPolygon(b, poly.ToArray());
                using (var pen = new Pen(shore, 2f)) g.DrawLine(pen, p(run[0], level), p(run[run.Count - 1], level));
                foreach (double x in new[] { run[0], run[run.Count - 1] })
                {
                    var q = p(x, level);
                    using (var b = new SolidBrush(shore)) g.FillEllipse(b, q.X - 3.5f, q.Y - 3.5f, 7, 7);
                }
                run.Clear();
            };
            foreach (double x in xs.Where(x => x > 22 && x < 78))
                if (ground(x) < level) run.Add(x); else flush();
            flush();
            using (var pen = new Pen(Color.FromArgb(185, 200, 215), 1.8f)) g.DrawLines(pen, xs.Select(x => p(x, ground(x))).ToArray());
            var seed = p(42, ground(42));
            using (var pen = new Pen(Color.FromArgb(240, 170, 60), 1.8f)) { g.DrawLine(pen, seed.X - 5, seed.Y, seed.X + 5, seed.Y); g.DrawLine(pen, seed.X, seed.Y - 5, seed.X, seed.Y + 5); }
            Tag(g, seed.X, seed.Y + 14, "punto señalado", Color.FromArgb(240, 190, 90));
            Tag(g, p(33, 0).X, p(33, level).Y - 12, "cota del relleno", shore);
            Tag(g, p(61, 0).X, p(61, ground(61)).Y - 12, "isla", InfoText);
            Info(g, r, true,
                "Se rellena lo que queda bajo la cota y está unido al punto; las islas quedan",
                "Si el relleno se sale, avisa y dice hasta qué cota se puede llenar",
                "Informa de volumen exacto y por mallas de " + M(o.CellSize) + " m, área y profundidad máxima",
                (o.Draw ? "Dibuja la orilla en SUP-EXPLANADA" : "Sin dibujo") + (o.AddToSet ? " · al conjunto" : "") + (o.MakeCurrent ? " · pasa a ser la actual" : ""));
        }
    }
}
