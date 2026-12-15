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
        // Vista previa de los comandos de secciones (spec 007): una transversal de muestra con un terreno inclinado y ondulado (gris) y la sección de proyecto
        // calculada con los datos del cuadro (mismo núcleo que el comando): plataforma por vectores, pie de firme y taludes de desmonte y terraplén.

        static Color SecColor(string code)
        {
            switch (code)
            {
                case "0": return Color.FromArgb(230, 70, 70);
                case "30": return Color.White;
                case "45": return Color.FromArgb(0, 190, 210);
                case "48": return Color.FromArgb(200, 90, 200);
                case "80": return Color.FromArgb(240, 210, 60);
                case "139": return Color.FromArgb(90, 210, 90);
                case "119": return Color.FromArgb(90, 150, 240);
                default: return Color.Gray;
            }
        }

        static void SectionPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as SectionBaseOptions;
            if (o == null) return;
            TypicalSection sec;
            try { sec = o.BuildSection(); }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException)
            {
                Info(g, r, false, "Sección no válida:", ex.Message);
                return;
            }
            bool tierra = o.Level == NivelSeccion.Tierra;
            var terrain = new List<TraPoint>();
            for (double x = -15; x <= 15.01; x += 0.5)
                terrain.Add(new TraPoint { Offset = x, Elevation = 99.2 + 0.09 * x + 0.5 * Math.Sin(x / 5.0), Layer = RefProgram.Code });
            var s = SectionSolver.Solve(sec, 0, 100, o.Bombeo, o.Bombeo, 0, 0, terrain, tierra);
            float w = r.Width - 30, h = r.Height - 140;
            double kx = w / 30.0, ky = Math.Min(kx, h / 6.0);
            Func<double, double, PointF> map = (x, z) => new PointF(r.Left + 15 + (float)((x + 15) * kx), r.Top + 70 + (float)(h * 0.5 - (z - 100) * ky));
            using (var pen = new Pen(Color.FromArgb(110, 120, 130), 1.5f))
                g.DrawLines(pen, terrain.Select(t => map(t.Offset, t.Elevation)).ToArray());
            var pts = s.Points;
            for (int i = 0; i + 1 < pts.Count; i++)
                using (var pen = new Pen(i + 1 < pts.Count && pts[i].Code == "0" ? SecColor("30") : SecColor(Segment(pts[i], pts[i + 1])), 2.2f))
                    g.DrawLine(pen, map(pts[i].Offset, pts[i].Elevation), map(pts[i + 1].Offset, pts[i + 1].Elevation));
            foreach (var p in pts)
                using (var b = new SolidBrush(SecColor(p.Code.Split(',')[0])))
                {
                    var q = map(p.Offset, p.Elevation);
                    g.FillEllipse(b, q.X - 3, q.Y - 3, 6, 6);
                }
            var info = new List<string>
            {
                (tierra ? "Nivel Tierra (subrasante)" : "Nivel Firme (plataforma)") + ": " + pts.Count + " puntos en la sección de muestra",
                "Plataforma " + SectionText.FormatVectors(sec.Left)
            };
            if (s.Warnings.Count > 0) info.Add(s.Warnings[0].Substring(s.Warnings[0].IndexOf(':') + 2));
            Info(g, r, false, info.ToArray());
            Note(g, r, "Códigos: 0 eje, 30 carril, 45 arcén, 48 berma, 80 pie de firme, 139 talud de desmonte, 119 de terraplén. El terreno de la muestra no es el real.");
        }

        // el tramo entre dos puntos toma el color del punto exterior si es el talud, y el de la plataforma si no
        static string Segment(SectionPoint a, SectionPoint b)
        {
            return (b.Code ?? "").Split(',')[0];
        }
    }
}
