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
        // Vistas previas de los listados de replanteo por segmento (spec 027b): una sección de muestra resuelta con el mismo núcleo que el listado, con las líneas
        // que saldrían resaltadas y con su código; y en Transversales, un perfil del terreno con los puntos que se replantean.

        static ProjectProfile SampleSegmentProfile()
        {
            var s = new TypicalSection();
            foreach (var list in new[] { s.Left, s.Right })
            {
                var lane = new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2 };
                lane.Layers.Add(new PavementLayer("Rodadura", "MB", 0.05)); lane.Layers.Add(new PavementLayer("Base", "ZA", 0.25));
                list.Add(lane);
                list.Add(new PlatformVector { Kind = PlatformKind.Shoulder, Dx = 1.5, SlopePercent = -4 });
            }
            s.DitchLeft.Add(new DitchPoint(0.8, -0.5)); s.DitchLeft.Add(new DitchPoint(1.8, 0.1));
            // terreno en ladera: desmonte a la izquierda y terraplén a la derecha
            var ground = new List<TraPoint> { new TraPoint { Offset = -30, Elevation = 105.5 }, new TraPoint { Offset = 30, Elevation = 95.5 } };
            return ProjectProfile.FromSection(s, 0, 100, 0, 0, 0, 0, ground);
        }

        static void SegmentStakePreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as SegmentStakeCadOptions ?? new SegmentStakeCadOptions();
            var inv = CultureInfo.InvariantCulture;
            var pr = SampleSegmentProfile();
            var lines = SectionLines.Of(pr);
            var sel = o.Selection();
            var side = (StakeSide)(int)o.Side;
            Func<SectionLinePoint, bool> onSide = p => p.Side == 0 || side == StakeSide.Both || p.Side == (side == StakeSide.Left ? -1 : 1);

            double minX = pr.Vertices[0].X - 2, maxX = pr.Vertices[pr.Vertices.Count - 1].X + 2;
            double minZ = pr.Vertices.Min(v => v.ZBottom) - 1.2, maxZ = pr.Vertices.Max(v => v.ZTop) + 2.2;
            var plot = new RectangleF(r.Left + 10, r.Top + 16, r.Width - 20, Math.Max(90, r.Height - 190));
            Func<double, double, PointF> P = (x, z) => new PointF(plot.Left + (float)((x - minX) / (maxX - minX) * plot.Width), plot.Bottom - (float)((z - minZ) / (maxZ - minZ) * plot.Height));

            var clip = g.Clip; g.SetClip(plot);
            using (var ground = new Pen(Color.FromArgb(110, 170, 110), 1.4f)) g.DrawLines(ground, pr.Terrain.Select(t => P(t.Offset, t.Elevation)).ToArray());
            using (var sub = new Pen(Color.FromArgb(110, 120, 135), 1f) { DashStyle = DashStyle.Dash }) g.DrawLines(sub, pr.Vertices.Select(v => P(v.X, v.ZBottom)).ToArray());
            using (var top = new Pen(Color.FromArgb(225, 225, 225), 1.7f)) g.DrawLines(top, pr.Vertices.Select(v => P(v.X, v.ZTop)).ToArray());
            using (var axis = new Pen(Color.FromArgb(80, 130, 220), 1f)) g.DrawLine(axis, P(0, minZ), P(0, maxZ));
            g.Clip = clip;

            var marks = new List<KeyValuePair<PointF, string>>();
            if (o.Listing == ListadoSegmento.Capas)
            {
                List<double> ds;
                try { ds = SegmentStakeCadOptions.Numbers(o.Distances, "Distancia"); } catch (FormatException) { ds = new List<double>(); }
                foreach (double d in ds.Distinct())
                {
                    double z;
                    if (!LayerListing.GradeAt(pr, d, out z)) { if (d > minX && d < maxX) marks.Add(new KeyValuePair<PointF, string>(P(d, 100), "sin cota")); continue; }
                    string layer = (o.Layer ?? "").Trim();
                    double depth = 0;
                    if (layer.Equals("Base", StringComparison.OrdinalIgnoreCase)) depth = 0.05;
                    else if (layer.Equals(LayerListing.SubgradeLayer, StringComparison.OrdinalIgnoreCase)) depth = 0.4;
                    marks.Add(new KeyValuePair<PointF, string>(P(d, z - depth - o.Thickness), d.ToString("0.##", inv)));
                }
            }
            else
            {
                foreach (var p in lines)
                {
                    bool take;
                    string code = p.Code;
                    switch (o.Listing)
                    {
                        case ListadoSegmento.Plataformas:
                            take = onSide(p) && (SegmentLineSelection.IsPlatform(p.Kind) || p.Kind == SectionLineKind.FirmEdge);
                            code = p.Kind == SectionLineKind.Axis ? "0" : p.Kind == SectionLineKind.Lane ? "30" : p.Kind == SectionLineKind.Shoulder ? "45" : "80";
                            break;
                        case ListadoSegmento.Cunetas: take = onSide(p) && (p.Kind == SectionLineKind.DitchEdge || p.Kind == SectionLineKind.DitchBottom); code = p.Kind == SectionLineKind.DitchEdge ? "98" : "97"; break;
                        case ListadoSegmento.Taludes: take = onSide(p) && p.Kind == SectionLineKind.SlopeToe; code = "200"; break;
                        case ListadoSegmento.Cotas: take = sel.Accepts(p) || (p.Kind == SectionLineKind.DitchBottom && sel.Ditches && onSide(p)); code = p.Name; break;
                        default: take = sel.Accepts(p); break;
                    }
                    if (take) marks.Add(new KeyValuePair<PointF, string>(P(p.Offset, p.Z), code));
                }
            }
            using (var font = new Font("Segoe UI", 7.5f))
            using (var dot = new SolidBrush(Color.FromArgb(255, 213, 79)))
            using (var lead = new Pen(Color.FromArgb(110, 255, 213, 79), 1f))
            {
                int k = 0;
                foreach (var m in marks.OrderBy(x => x.Key.X))
                {
                    g.FillEllipse(dot, m.Key.X - 3, m.Key.Y - 3, 6, 6);
                    var size = g.MeasureString(m.Value, font);
                    float y = plot.Top + 2 + (k++ % 4) * (size.Height + 1);
                    float x = Math.Max(r.Left + 2, Math.Min(r.Right - size.Width - 2, m.Key.X - size.Width / 2));
                    g.DrawLine(lead, m.Key.X, m.Key.Y - 3, m.Key.X, y + size.Height);
                    g.DrawString(m.Value, font, Brushes.White, x, y);
                }
            }

            bool bases = !string.IsNullOrWhiteSpace(o.StationName) && (o.Listing == ListadoSegmento.Lineas || o.Listing == ListadoSegmento.Capas);
            Info(g, r, false,
                SegmentStakeCommandsTitle(o.Listing) + "   ·   " + marks.Count + " puntos en esta sección",
                "P.K. cada " + o.Interval.ToString("0.###", inv) + " m" + (o.CurveInterval > 0 ? " (curva " + o.CurveInterval.ToString("0.###", inv) + ")" : "") + (o.Singular ? " y singulares" : "") + (o.PkEnd > o.PkStart ? ", de " + o.PkStart.ToString("0.###", inv) + " a " + o.PkEnd.ToString("0.###", inv) : ""),
                o.Listing == ListadoSegmento.Capas || o.Listing == ListadoSegmento.Lineas
                    ? "Capa " + (string.IsNullOrWhiteSpace(o.Layer) ? "Rasante" : o.Layer.Trim()) + (o.Thickness != 0 ? ", espesor " + o.Thickness.ToString("0.###", inv) + " m" : "")
                    : "Lado " + o.Side.ToString().ToLowerInvariant(),
                bases ? "Bases " + o.StationName + (string.IsNullOrWhiteSpace(o.ReferenceName) ? "" : " y " + o.ReferenceName) : "Sin bases: solo coordenadas");
            Note(g, r, "Sección de muestra: desmonte con cuneta a la izquierda y terraplén a la derecha. Amarillo: los puntos del listado.");
        }

        static string SegmentStakeCommandsTitle(ListadoSegmento l)
        {
            return l == ListadoSegmento.Lineas ? "Líneas" : l == ListadoSegmento.Cotas ? "Tabla de cotas" : l == ListadoSegmento.Plataformas ? "Plataformas" : l == ListadoSegmento.Cunetas ? "Cunetas"
                : l == ListadoSegmento.Taludes ? "Taludes" : "Capas";
        }

        static void TraStakePreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = opt as TraStakeCadOptions ?? new TraStakeCadOptions();
            var inv = CultureInfo.InvariantCulture;
            var pts = new[] { new[] { -25.0, 3.4 }, new[] { -18.0, 2.6 }, new[] { -9.0, 1.6 }, new[] { -2.0, 0.4 }, new[] { 0.0, 0.2 }, new[] { 6.0, -0.5 }, new[] { 13.0, -1.1 }, new[] { 19.0, -1.2 }, new[] { 25.0, -1.4 } };
            var plot = new RectangleF(r.Left + 14, r.Top + 30, r.Width - 28, Math.Max(80, r.Height - 190));
            Func<double, double, PointF> P = (x, z) => new PointF(plot.Left + (float)((x + 27) / 54 * plot.Width), plot.Bottom - (float)((z + 3) / 8 * plot.Height));
            using (var ground = new Pen(Color.FromArgb(110, 170, 110), 1.6f)) g.DrawLines(ground, pts.Select(p => P(p[0], p[1])).ToArray());
            using (var axis = new Pen(Color.FromArgb(80, 130, 220), 1f)) g.DrawLine(axis, P(0, -3), P(0, 5));
            int n = 0;
            using (var dot = new SolidBrush(Color.FromArgb(255, 213, 79)))
            using (var off = new SolidBrush(Color.FromArgb(90, 100, 115)))
                foreach (var p in pts)
                {
                    bool take = o.Side == LadoReplanteo.Ambos || (o.Side == LadoReplanteo.Izquierda ? p[0] <= 0 : p[0] >= 0);
                    var at = P(p[0], p[1]);
                    g.FillEllipse(take ? dot : off, at.X - 3.5f, at.Y - 3.5f, 7, 7);
                    if (take) n++;
                }
            Info(g, r, false,
                "Vértices del .TRA sobre el eje   ·   " + n + " en este perfil de muestra",
                "Códigos: " + (string.IsNullOrWhiteSpace(o.Codes) ? "todos" : o.Codes) + "   ·   lado " + o.Side.ToString().ToLowerInvariant(),
                o.PkEnd > o.PkStart ? "P.K. de " + o.PkStart.ToString("0.###", inv) + " a " + o.PkEnd.ToString("0.###", inv) : "Todos los P.K. del fichero desde " + o.PkStart.ToString("0.###", inv),
                string.IsNullOrWhiteSpace(o.StationName) ? "Sin bases: solo coordenadas" : "Bases " + o.StationName + (string.IsNullOrWhiteSpace(o.ReferenceName) ? "" : " y " + o.ReferenceName));
            Note(g, r, "Amarillo: puntos que se replantean (los demás quedan fuera por el lado). Perfil de muestra.");
        }
    }
}
