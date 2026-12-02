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
        // Vista previa de Calcular Talud (spec 052): una polilínea abierta de muestra sobre un terreno inclinado, con el contacto, las líneas de rotura
        // y los peines calculados con el mismo núcleo que el comando (SlopeContact, SlopeCombs).

        static readonly Color TaludContact = Color.FromArgb(230, 90, 230);
        static readonly Color TaludLine = Color.FromArgb(90, 130, 255);
        static readonly Color TaludCut = Color.FromArgb(235, 90, 80);
        static readonly Color TaludFill = Color.FromArgb(70, 220, 230);

        /// <summary>Terreno de muestra: una ladera que sube hacia el noreste con un valle suave (cotas en m).</summary>
        static Tin TaludSampleTin()
        {
            int n = 41; double step = 2.5;
            var xs = new List<double>(); var ys = new List<double>(); var zs = new List<double>();
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double x = i * step, y = j * step;
                    xs.Add(x); ys.Add(y); zs.Add(100 + 0.22 * x + 6 * Math.Sin(y / 14.0));
                }
            var tris = new List<int>();
            for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                    tris.AddRange(new[] { a, b, d, a, d, c });
                }
            return new Tin(xs.ToArray(), ys.ToArray(), zs.ToArray(), tris.ToArray());
        }

        static void TaludPreview(Graphics g, Rectangle r, TaludSettings o)
        {
            Prepare(g, r);
            var inv = CultureInfo.InvariantCulture;
            int h = Math.Max(120, (int)(r.Height * 0.66));
            var plan = new Rectangle(r.X + 10, r.Y + 8, r.Width - 20, h);
            using (var pen = new Pen(Color.Gray, 1f)) g.DrawRectangle(pen, plan);
            var pts = new[] { new XYZ(30, 18, 108), new XYZ(30, 58, 108), new XYZ(70, 80, 108) };
            Func<double, double, PointF> T = (x, y) => new PointF(plan.X + 8 + (float)(x / 100.0 * (plan.Width - 16)), plan.Bottom - 8 - (float)(y / 100.0 * (plan.Height - 16)));
            try
            {
                var tin = TaludSampleTin();
                bool both = o.Ascending && o.Descending;
                var co = new ContactOptions
                {
                    Points = pts, Side = ContactSide.Left, CutSlopes = new[] { Math.Max(0.05, o.CutSlope) }, FillSlopes = new[] { Math.Max(0.05, o.FillSlope) },
                    UseCut = o.Ascending, UseFill = o.Descending,
                    Round = o.Round ? new[] { true, true, true } : null
                };
                if (!co.UseCut && !co.UseFill) co.UseCut = co.UseFill = true;
                var res = SlopeContact.Calculate(tin, co);
                if (o.DrawLines) using (var pen = new Pen(TaludLine, 1f)) foreach (var l in res.Roturas) g.DrawLine(pen, T(l[0].X, l[0].Y), T(l[1].X, l[1].Y));
                if (o.DrawCombs)
                {
                    var combs = SlopeCombs.Build(res, co, new CombOptions { ShortCount = o.ShortCount, Spacing = Math.Max(0.5, o.Spacing), ShortLength = o.ShortLength, LongLength = o.LongLength });
                    foreach (var c in combs)
                        using (var pen = new Pen(c.Rising ? TaludCut : TaludFill, 1f)) g.DrawLine(pen, T(c.X1, c.Y1), T(c.X2, c.Y2));
                }
                using (var pen = new Pen(TaludContact, 2f))
                    foreach (var chain in res.Chains) if (chain.Count > 1) g.DrawLines(pen, chain.Select(p => T(p.X, p.Y)).ToArray());
            }
            catch (Exception) { }
            using (var pen = new Pen(Color.White, 2f)) g.DrawLines(pen, pts.Select(p => T(p.X, p.Y)).ToArray());
            for (int i = 0; i < pts.Length; i++) Tag(g, T(pts[i].X, pts[i].Y).X + 5, T(pts[i].X, pts[i].Y).Y - 14, (i + 1).ToString(inv), Color.White);
            Tag(g, T(30, 38).X + 5, T(30, 38).Y, "tramo 1", Color.Gray);
            Tag(g, T(50, 69).X, T(50, 69).Y + 4, "tramo 2", Color.Gray);

            var lines = new List<string>();
            lines.Add("Polilínea blanca; contacto en magenta, hacia su izquierda");
            lines.Add((o.Ascending ? "Ascendente " + o.CutSlope.ToString("0.###", inv) + " (h/v)" : "Sin ascendente") + " · " + (o.Descending ? "descendente " + o.FillSlope.ToString("0.###", inv) + " (h/v)" : "sin descendente"));
            lines.Add((o.DrawLines ? "Con líneas de rotura (azul)" : "Sin líneas de rotura") + " · " + (o.DrawCombs ? "con peines (rojo y cian)" : "sin peines") + (o.Round ? " · esquinas redondeadas" : ""));
            Info(g, new Rectangle(r.X, plan.Bottom + 2, r.Width, r.Bottom - plan.Bottom - 2), true, lines.ToArray());
        }
    }
}
