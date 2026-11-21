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
        // Vistas previas de la edición de curvas (spec 022b): curvas de muestra «antes» (arriba) y «después» (abajo) con las opciones actuales, calculadas con el mismo núcleo.

        static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        static CurveLine CvLine(bool closed, params double[] xy)
        {
            var l = new CurveLine(); l.Closed = closed;
            for (int i = 0; i + 1 < xy.Length; i += 2) l.Pts.Add(new XYZ(xy[i], xy[i + 1], 100));
            return l;
        }

        /// <summary>Curva de muestra de 300 m de largo con 60 vértices y un ruido de unos 0,4 m.</summary>
        static CurveLine CvNoisy()
        {
            var rnd = new Random(11); var l = new CurveLine();
            for (int i = 0; i <= 60; i++) { double x = i * 5; l.Pts.Add(new XYZ(x, 22 * Math.Sin(x / 45.0) + 0.8 * (rnd.NextDouble() - 0.5), 100)); }
            return l;
        }

        static readonly Color CvBefore = Color.FromArgb(130, 150, 170), CvAfter = Color.FromArgb(0, 190, 210), CvMajor = Color.FromArgb(235, 110, 90), CvMark = Color.FromArgb(240, 200, 60);

        /// <summary>Dibuja polilíneas ajustadas a un rectángulo (la misma escala para todas las de la lista) y devuelve el factor.</summary>
        static void CvDraw(Graphics g, RectangleF area, IList<CurveLine> lines, IList<Color> colors, bool vertices, bool bounds = true, IList<CurveLine> frame = null)
        {
            var all = (frame ?? lines).Concat(lines).SelectMany(l => l.Pts).ToList();
            if (all.Count == 0) return;
            double x0 = all.Min(p => p.X), x1 = all.Max(p => p.X), y0 = all.Min(p => p.Y), y1 = all.Max(p => p.Y);
            double sx = (area.Width - 10) / Math.Max(1e-9, x1 - x0), sy = (area.Height - 10) / Math.Max(1e-9, y1 - y0);
            double k = Math.Min(sx, sy);
            float ox = area.Left + 5 + (float)((area.Width - 10 - (x1 - x0) * k) / 2), oy = area.Bottom - 5 - (float)((area.Height - 10 - (y1 - y0) * k) / 2);
            Func<XYZ, PointF> pt = p => new PointF(ox + (float)((p.X - x0) * k), oy - (float)((p.Y - y0) * k));
            using (var fr = new Pen(Color.FromArgb(60, 75, 90))) g.DrawRectangle(fr, area.X, area.Y, area.Width, area.Height);
            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i]; if (l.Count < 2) continue;
                var pts = l.Pts.Select(pt).ToList();
                if (l.Closed) pts.Add(pts[0]);
                using (var pen = new Pen(colors[Math.Min(i, colors.Count - 1)], 1.6f)) g.DrawLines(pen, pts.ToArray());
                if (vertices && l.Count < 160)
                    using (var b = new SolidBrush(colors[Math.Min(i, colors.Count - 1)])) foreach (var p in pts) g.FillEllipse(b, p.X - 1.8f, p.Y - 1.8f, 3.6f, 3.6f);
            }
        }

        static void CvPair(Graphics g, Rectangle r, IList<CurveLine> before, IList<CurveLine> after, IList<Color> cb, IList<Color> ca, bool vertices)
        {
            float h = (r.Height - 100) / 2f;
            var top = new RectangleF(r.Left + 14, r.Top + 24, r.Width - 28, h);
            var bot = new RectangleF(r.Left + 14, r.Top + 32 + h + 10, r.Width - 28, h);
            var frame = before.Concat(after).ToList();
            CvDraw(g, top, before, cb, vertices, true, frame);
            CvDraw(g, bot, after, ca, vertices, true, frame);
            Tag(g, top.Left + 22, top.Top - 10, "Antes", InfoText);
            Tag(g, bot.Left + 28, bot.Top - 10, "Después", InfoText);
        }

        static int CvCount(IEnumerable<CurveLine> l) => l.Sum(x => x.Count);

        static void CurvePreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var one = new[] { CvBefore }; var two = new[] { CvAfter };
            string[] info; string note;
            if (opt is CurveGeneralizeOptions go)
            {
                var s = CvNoisy();
                double tol = go.Tolerance > 0 ? go.Tolerance : CurveGeneralize.DefaultTolerance(Math.Max(1, go.Scale));
                int rm;
                var res = go.Method == MetodoGeneralizar.DouglasPeucker ? CurveGeneralize.DouglasPeucker(s, tol, out rm) : CurveGeneralize.Visvalingam(s, tol * tol, out rm);
                CvPair(g, r, new[] { s }, new[] { res }, one, two, true);
                info = new[] { go.Method + ", tolerancia " + N(tol) + " m (escala 1:" + N(go.Scale) + ")", CvCount(new[] { s }) + " → " + res.Count + " vértices en la muestra de 300 m" };
                note = "Con una escala mayor la tolerancia crece y la curva se simplifica más.";
            }
            else if (opt is CurveFilterOptions fo)
            {
                var s = CvNoisy(); CurveLine res;
                switch (fo.Method)
                {
                    case MetodoFiltrarCurvas.Tunel: res = CurveFilter.Tunnel(s, fo.AddDistance, fo.RemoveDistance, fo.AngleDegrees, out int a, out int rr); break;
                    case MetodoFiltrarCurvas.PuntoMedio: res = fo.MaxLength >= fo.MinLength ? CurveFilter.MidPoint(s, fo.MinLength, fo.MaxLength) : s; break;
                    default: res = CurveFilter.InteriorSegment(s, fo.Size, out int ri); break;
                }
                CvPair(g, r, new[] { s }, new[] { res }, one, two, true);
                info = new[] { "Filtrado " + fo.Method, CvCount(new[] { s }) + " → " + res.Count + " vértices en la muestra de 300 m" };
                note = "Túnel, punto medio y segmento interior reducen o reparten los vértices de otra forma.";
            }
            else if (opt is CurveSmoothOptions so)
            {
                var s = CvLine(false, 0, 0, 30, 25, 60, 5, 90, 30, 120, 10);
                var res = CurveSmooth.Apply(s, Math.Max(1, Math.Min(10, so.Factor)));
                CvPair(g, r, new[] { s }, new[] { res }, one, two, true);
                info = new[] { "Factor " + so.Factor + ": " + s.Count + " → " + res.Count + " vértices", "Pasa por todos los vértices originales" };
                note = "Catmull-Rom: más factor, más puntos por tramo y una curva más fina.";
            }
            else if (opt is CurveDiscretizeOptions dop)
            {
                var s = CvLine(false, 0, 0, 40, 10, 80, 0);
                var res = CurveDiscretize.Apply(s, Math.Max(1, dop.Interval * 4), out int add);
                CvPair(g, r, new[] { s }, new[] { res }, one, two, true);
                info = new[] { "Intervalo " + N(dop.Interval) + " m (la muestra lo escala ×4)", add + " vértices añadidos" };
                note = "Los arcos se sustituyen por tramos rectos cada intervalo.";
            }
            else if (opt is CurveJoinSettings jo)
            {
                var a = CvLine(false, 0, 0, 30, 10); var b = CvLine(false, 30.005, 10, 60, 0); var c = CvLine(false, 63, -2, 90, 8);
                var res = CurveJoin.Apply(new[] { a, b, c }, new CurveJoinOptions { Tolerance = jo.Tolerance, InsertMidVertex = jo.InsertMidVertex, RemoveEndVertices = jo.RemoveEndVertices }, out var rep);
                var cols = new[] { CvAfter, CvMajor, CvMark, Color.FromArgb(170, 220, 120) };
                CvPair(g, r, new[] { a, b, c }, res, new[] { CvBefore, CvMajor, CvMark }, cols, true);
                info = new[] { "Tolerancia " + N(jo.Tolerance) + " m: " + rep.Joined + " uniones", "La muestra tiene huecos de 0,005 m y de 3 m" };
                note = "Los extremos más cercanos dentro de la tolerancia se unen; el resto queda aparte.";
            }
            else if (opt is CurveSplitOptions)
            {
                var l = CvLine(false, 0, 0, 60, 20, 120, 0); var rf = CvLine(false, 40, -15, 40, 35, 85, 35, 85, -15);
                var res = CurveSplit.Apply(new[] { l }, rf, out int cut);
                CvPair(g, r, new[] { l, rf }, res, new[] { CvBefore, CvMark }, new[] { CvAfter, CvMajor, CvMark, Color.FromArgb(170, 220, 120) }, true);
                info = new[] { cut + " cruces: " + res.Count + " polilíneas", "El vértice de cruce queda en las dos partes" };
                note = "Cada cruce con la referencia parte la polilínea (cada parte en un color).";
            }
            else if (opt is CurveClipOptions co)
            {
                var l1 = CvLine(false, 0, 10, 120, 10); var l2 = CvLine(false, 0, 30, 120, 50);
                var ring = new List<IList<XYZ>> { new List<XYZ> { new XYZ(35, -5, 0), new XYZ(85, -5, 0), new XYZ(85, 60, 0), new XYZ(35, 60, 0) } };
                var res = CurveClip.Apply(new[] { l1, l2 }, ring, co.Zone == ZonaRecorte.Interior);
                CvPair(g, r, new[] { l1, l2, CvLine(true, 35, -5, 85, -5, 85, 60, 35, 60) }, res, new[] { CvBefore, CvBefore, CvMark }, new[] { CvAfter, CvMajor, CvAfter, CvMajor }, false);
                info = new[] { "Se borra el " + (co.Zone == ZonaRecorte.Interior ? "interior" : "exterior") + " del borde (amarillo)", res.Count + " tramos resultantes" };
                note = "El corte es exacto en el cruce con el borde.";
            }
            else if (opt is CurveSeparateOptions se)
            {
                var ls = new List<CurveLine>(); var cols = new List<Color>(); int maj = 0;
                for (int i = 0; i < 8; i++)
                {
                    var l = CvLine(false, 0, i * 8, 40, i * 8 + 5 * Math.Sin(i), 80, i * 8 + 2, 120, i * 8 - 1); double z = 100 + i * 5;
                    ls.Add(l); bool m = se.Multiple > 0 && CurveContourTools.IsMajor(z, se.Multiple, se.Tolerance); if (m) maj++; cols.Add(m ? CvMajor : CvBefore);
                }
                float h = r.Height - 95;
                CvDraw(g, new RectangleF(r.Left + 14, r.Top + 24, r.Width - 28, h), ls, cols, false);
                Tag(g, r.Left + 40, r.Top + 14, "Cotas 100 a 135 (de 5 en 5)", InfoText);
                info = new[] { maj + " directoras (rojo) de 8 curvas de muestra", "Múltiplo " + N(se.Multiple) + " m, tolerancia " + N(se.Tolerance) + " m", se.MajorLayer + " / " + se.NormalLayer };
                note = "Las directoras van a su capa; las demás, a la de normales.";
                Info(g, r, false, info); Note(g, r, note); return;
            }
            else if (opt is CurveElevationOptions eo)
            {
                var s = CvLine(false, 0, 0, 30, 15, 60, 5, 90, 25, 120, 10);
                for (int i = 0; i < s.Count; i++) s.Pts[i] = new XYZ(s.Pts[i].X, s.Pts[i].Y, 100 + i * 4);
                CurveLine res;
                switch (eo.Mode)
                {
                    case ModoCotaCurva.Completa: res = CurveContourTools.SetAllZ(s, eo.Z); break;
                    case ModoCotaCurva.Vertice: res = CurveContourTools.SetVertexZ(s, 2, eo.Z); break;
                    case ModoCotaCurva.Interpolado: res = CurveContourTools.InterpolateVertexZ(s, 2); break;
                    default: res = CurveContourTools.InterpolateBetween(s, 1, 3); break;
                }
                CvPair(g, r, new[] { s }, new[] { res }, one, two, true);
                float h = (r.Height - 100) / 2f;
                var top = new RectangleF(r.Left + 14, r.Top + 24, r.Width - 28, h); var bot = new RectangleF(r.Left + 14, r.Top + 32 + h + 10, r.Width - 28, h);
                for (int i = 0; i < s.Count; i++)
                {
                    float x = top.Left + 10 + (top.Width - 20) * i / (s.Count - 1);
                    Tag(g, x, top.Bottom - 8, N(s.Pts[i].Z), InfoText);
                    Tag(g, x, bot.Bottom - 8, N(res.Pts[i].Z), CvAfter);
                }
                info = new[] { "Modo: " + eo.Mode, "Las cotas se ven bajo cada vértice (la muestra se interpola en el vértice 3 o entre el 2 y el 4)" };
                note = "Arriba, las cotas antes; abajo, después.";
            }
            else if (opt is CurveElevateOptions)
            {
                var l = CvLine(false, 0, 0, 120, 0);
                var cs = new List<CurveLine>();
                for (int i = 0; i < 3; i++) { var c = CvLine(false, 20 + i * 40, -12, 20 + i * 40, 12); c.Pts = c.Pts.Select(p => new XYZ(p.X, p.Y, 100 + i * 5)).ToList(); cs.Add(c); }
                var res = CurveContourTools.ElevateToContours(l, cs, out int n);
                CvPair(g, r, new[] { l, cs[0], cs[1], cs[2] }, new[] { res }, new[] { CvBefore, CvMark, CvMark, CvMark }, two, true);
                info = new[] { n + " cruces con curvas de nivel", res.Count + " vértices con cota " + N(res.Pts.Min(p => p.Z)) + " a " + N(res.Pts.Max(p => p.Z)) };
                note = "La polilínea gana un vértice en cada curva, con su cota.";
            }
            else if (opt is CurveInterpolateOptions io)
            {
                var a = CvLine(false, 0, 0, 40, 6, 80, 0, 120, 8); var b = CvLine(false, 0, 40, 45, 52, 80, 44, 120, 50);
                a.Pts = a.Pts.Select(p => new XYZ(p.X, p.Y, 100)).ToList(); b.Pts = b.Pts.Select(p => new XYZ(p.X, p.Y, 110)).ToList();
                var res = CurveInterpolate.Apply(a, b, Math.Max(1, Math.Min(12, io.Count)));
                var lines = new List<CurveLine> { a, b }; lines.AddRange(res);
                var cols = new List<Color> { CvBefore, CvBefore }; cols.AddRange(res.Select(x => CvAfter));
                float h = r.Height - 95;
                CvDraw(g, new RectangleF(r.Left + 14, r.Top + 24, r.Width - 28, h), lines, cols, false);
                Tag(g, r.Left + 40, r.Top + 14, "Dos curvas y las intermedias", InfoText);
                info = new[] { io.Count + " curvas intermedias (cotas de 100 a 110)", "Casado de vértices entre las dos curvas" };
                note = "Las curvas intermedias reparten la distancia y la cota en partes iguales.";
                Info(g, r, false, info); Note(g, r, note); return;
            }
            else return;
            Info(g, r, false, info);
            Note(g, r, note);
        }
    }
}
