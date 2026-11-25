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
        // ------------------------------------------------------------- Ayudas de la edición de puntos (spec 021)

        static EditPoint SP(string name, double x, double y, double z, string code = "", string layer = "PUNTOS", int level = 0)
        {
            return new EditPoint { Name = name, X = x, Y = y, Z = z, Code = code, Layer = layer, Level = level, Tag = name };
        }

        static string F2(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        /// <summary>Tabla «antes → después» con los puntos de ejemplo (las columnas que cambian se resaltan).</summary>
        static void BeforeAfter(Graphics g, Rectangle r, string[] headers, List<string[]> before, List<string[]> after, string note)
        {
            Prepare(g, r);
            int cols = headers.Length;
            float x0 = r.Left + 12, y0 = r.Top + 10, rowH = 20f, colW = (r.Width - 24 - 16) / (2f * cols);
            using (var f = new Font("Consolas", 7.5f))
            using (var fb = new Font("Consolas", 7.5f, FontStyle.Bold))
            using (var head = new SolidBrush(Color.FromArgb(150, 165, 180)))
            using (var same = new SolidBrush(Color.FromArgb(205, 212, 220)))
            using (var changed = new SolidBrush(Color.FromArgb(255, 205, 80)))
            using (var line = new Pen(Color.FromArgb(60, 70, 82)))
            {
                for (int c = 0; c < cols; c++)
                {
                    g.DrawString(headers[c], fb, head, x0 + c * colW, y0);
                    g.DrawString(headers[c], fb, head, x0 + (cols + c) * colW + 16, y0);
                }
                g.DrawLine(line, x0, y0 + rowH - 3, r.Right - 12, y0 + rowH - 3);
                g.DrawString("→", fb, head, x0 + cols * colW + 2, y0 + rowH + 2);
                for (int i = 0; i < before.Count; i++)
                {
                    float y = y0 + rowH * (i + 1);
                    for (int c = 0; c < cols; c++)
                    {
                        g.DrawString(before[i][c], f, same, x0 + c * colW, y);
                        bool ch = before[i][c] != after[i][c];
                        g.DrawString(after[i][c], ch ? fb : f, ch ? changed : same, x0 + (cols + c) * colW + 16, y);
                    }
                }
            }
            Note(g, r, note);
        }

        static string[] Row(EditPoint p)
        {
            return new[] { p.Name, p.HasZ ? F2(p.Z) : "-", string.IsNullOrEmpty(p.Code) ? "·" : p.Code, p.Layer, p.Level.ToString() };
        }

        static List<string[]> Rows(IEnumerable<EditPoint> pts) { return pts.Select(Row).ToList(); }

        static List<EditPoint> Apply(List<EditPoint> pts, EditResult r)
        {
            var m = r.Modified.ToDictionary(p => (string)p.Tag);
            return pts.Select(p => m.ContainsKey((string)p.Tag) ? m[(string)p.Tag] : p).ToList();
        }

        static readonly string[] BAHead = { "Núm", "Cota", "Código", "Capa", "Nv" };

        /// <summary>Solo las columnas pedidas (la vista previa es estrecha): 0 Núm, 1 Cota, 2 Código, 3 Capa, 4 Nivel.</summary>
        static void BeforeAfterCols(Graphics g, Rectangle r, int[] cols, List<EditPoint> before, List<EditPoint> after, string note)
        {
            BeforeAfter(g, r, cols.Select(c => BAHead[c]).ToArray(), Rows(before).Select(x => cols.Select(c => x[c]).ToArray()).ToList(), Rows(after).Select(x => cols.Select(c => x[c]).ToArray()).ToList(), note);
        }

        // ------------------------------------------------------------- Cota, código, capa, nivel y renumerar

        static void ElevationPreview(Graphics g, Rectangle r, ElevationEditOptions o)
        {
            var pts = new List<EditPoint> { SP("1", 0, 0, 100.0), SP("2", 10, 0, 101.5), SP("3", 20, 0, 103.2), SP("4", 30, 0, 104.8), SP("5", 40, 0, 106.0) };
            SurfaceZ plane = delegate (double x, double y, out double z) { z = 102 + 0.05 * x; return x <= 35; };
            var mode = o.Mode == ModoCotaPunto.Absoluta ? ElevationMode.Absolute : ElevationMode.Relative;
            var res = o.FromSurface ? ElevationOps.ToSurface(pts, mode, o.Value, plane) : ElevationOps.SetZ(pts, mode, o.Value);
            BeforeAfterCols(g, r, new[] { 0, 1 }, pts, Apply(pts, res),
                o.FromSurface ? "Cota de la superficie (aquí un plano de ejemplo): el punto 5 cae fuera de ella y no cambia." : (o.Mode == ModoCotaPunto.Relativa ? "Relativa: se suma " + F2(o.Value) + " a cada cota." : "Absoluta: todas las cotas pasan a " + F2(o.Value) + "."));
        }

        static void CodeEditPreview(Graphics g, Rectangle r, CodeEditOptions o)
        {
            var codes = new[] { "", "ALB", "ALB I", "LEL,CAS", "BT,PT" };
            var pts = codes.Select((c, i) => SP((i + 1).ToString(), i * 10, 0, 100 + i, c)).ToList();
            EditResult res;
            string code = string.IsNullOrWhiteSpace(o.Code) ? "PT" : o.Code;
            switch (o.Operation)
            {
                case OperacionCodigo.Quitar: res = CodeOps.RemoveCode(pts, code, o.Separator); break;
                case OperacionCodigo.Sustituir: res = CodeOps.ReplaceCode(pts, code); break;
                default: res = CodeOps.AddCode(pts, code, !o.AtEnd, o.UseSeparator, o.Separator); break;
            }
            BeforeAfterCols(g, r, new[] { 0, 2 }, pts, Apply(pts, res), "Código de ejemplo «" + code + "»" + (string.IsNullOrWhiteSpace(o.Code) ? " (escriba el suyo en «Código»)." : "."));
        }

        static void LayerEditPreview(Graphics g, Rectangle r, LayerEditOptions o)
        {
            var codes = new[] { "", "ALB", "ALB I", "LEL I,CAS", "PTE,LTE I" };
            var pts = codes.Select((c, i) => SP((i + 1).ToString(), i * 10, 0, 100 + i, c)).ToList();
            var res = o.ByCode ? CodeOps.LayerByCode(pts, "PUNTOS") : CodeOps.SetLayer(pts, string.IsNullOrWhiteSpace(o.Layer) ? "(elija una capa)" : o.Layer);
            BeforeAfterCols(g, r, new[] { 2, 3 }, pts, Apply(pts, res), o.ByCode ? "La capa es el primer componente del código antes de coma o espacio; sin código, la capa de puntos." : "Todos los puntos pasan a la capa elegida.");
        }

        static void LevelEditPreview(Graphics g, Rectangle r, LevelEditOptions o)
        {
            var pts = Enumerable.Range(0, 5).Select(i => SP((i + 1).ToString(), i * 10, 0, 100 + i, "", "PUNTOS", i)).ToList();
            var res = Levels.SetLevel(pts, (int)o.Level);
            BeforeAfterCols(g, r, new[] { 0, 4 }, pts, Apply(pts, res), "Niveles: 0 por defecto, 1 relleno, 2 rotura, 3 información, 4 replanteo.");
        }

        static void RenumberPreview(Graphics g, Rectangle r, RenumberEditOptions o)
        {
            var pts = new[] { 2, 3, 5, 6, 8, 9 }.Select(n => SP(n.ToString(), n * 10, 0, 100 + n)).ToList();
            var res = Renumber.Apply(pts, new RenumberOptions { From = o.From, To = o.To, NewStart = (long)o.NewStart, KeepGaps = o.KeepGaps, Increment = (long)o.Increment, IgnoreAlphanumeric = o.IgnoreAlphanumeric });
            var after = Apply(pts, res);
            BeforeAfterCols(g, r, new[] { 0 }, pts, after, res.Warnings.Count > 0 ? res.Warnings[0] : (o.KeepGaps ? "Se respetan los saltos: nuevo = " + o.NewStart + " + (viejo − inicial)." : "Numeración correlativa de " + o.Increment + " en " + o.Increment + "."));
        }

        // ------------------------------------------------------------- Geometría: filtro, giro, traslado, interpolar, rejilla y pendiente

        /// <summary>Transformación metros → píxeles de un área de 60 × 36 m en el rectángulo de la vista previa.</summary>
        static Func<double, double, PointF> Frame(Rectangle r, double w = 60, double h = 36, double ox = 0, double oy = 0)
        {
            float mx = r.Left + 16, my = r.Top + 12, pw = r.Width - 32, ph = r.Height - 62;
            float s = (float)Math.Min(pw / w, ph / h);
            return (x, y) => new PointF(mx + (float)(x - ox) * s, my + ph - (float)(y - oy) * s);
        }

        static void Dot(Graphics g, PointF p, Color c, float rad = 3f) { using (var b = new SolidBrush(c)) g.FillEllipse(b, p.X - rad, p.Y - rad, 2 * rad, 2 * rad); }

        static void Label(Graphics g, PointF p, string text, Color c, float dx = 4, float dy = -14)
        {
            using (var f = new Font("Segoe UI", 7f)) using (var b = new SolidBrush(c)) g.DrawString(text, f, b, p.X + dx, p.Y + dy);
        }

        static void FilterPreview(Graphics g, Rectangle r, FilterEditOptions o)
        {
            Prepare(g, r);
            var rnd = new Random(7);
            var pts = new List<EditPoint>();
            int n = 1;
            for (int i = 0; i < 9; i++) pts.Add(SP((n++).ToString(), 6 + (i % 3) * 20 + rnd.NextDouble() * 5, 6 + (i / 3) * 11 + rnd.NextDouble() * 4, 100 + rnd.NextDouble() * 3));
            pts.Add(SP((n++).ToString(), pts[0].X + 0.8, pts[0].Y + 0.4, pts[0].Z + 0.1)); pts.Add(SP((n++).ToString(), pts[4].X + 1.5, pts[4].Y - 0.6, pts[4].Z + 2));
            pts.Add(SP((n++).ToString(), pts[8].X - 0.4, pts[8].Y + 1.1, pts[8].Z)); pts.Add(SP((n++).ToString(), pts[2].X - 2.2, pts[2].Y + 0.3, pts[2].Z - 0.3));
            var res = PointFilter.Apply(pts, new FilterOptions { MinDistance = Math.Max(0.0001, o.MinDistance), Use3D = o.Use3D, MoveToLayer = o.Action == AccionFiltro.CambiarCapa ? "X" : "" });
            var gone = new HashSet<string>(res.Erased.Concat(res.Modified).Select(p => p.Name));
            var P = Frame(r);
            foreach (var p in pts)
            {
                var c = P(p.X, p.Y);
                if (gone.Contains(p.Name))
                {
                    using (var pen = new Pen(Color.FromArgb(235, 90, 90), 1.6f)) { g.DrawLine(pen, c.X - 4, c.Y - 4, c.X + 4, c.Y + 4); g.DrawLine(pen, c.X - 4, c.Y + 4, c.X + 4, c.Y - 4); }
                    Label(g, c, p.Name, Color.FromArgb(235, 120, 120));
                }
                else { Dot(g, c, Color.FromArgb(225, 230, 236)); Label(g, c, p.Name, Color.FromArgb(150, 165, 180)); }
            }
            Note(g, r, res.Summary + ". " + (o.Action == AccionFiltro.Borrar ? "Los sobrantes (rojo) se borran" : "Los sobrantes (rojo) pasan a la capa " + o.Layer) + "; de cada pareja se conserva el de menor número.");
        }

        static void RotatePreview(Graphics g, Rectangle r, RotateEditOptions o)
        {
            Prepare(g, r);
            var pts = new List<EditPoint> { SP("1", 12, 8, 0), SP("2", 28, 8, 0), SP("3", 28, 20, 0), SP("4", 12, 20, 0), SP("5", 20, 14, 0) };
            double ox = 20, oy = 14;
            if (!string.IsNullOrWhiteSpace(o.OriginPoint)) { var op = Transform.FindOrigin(pts, o.OriginPoint); if (op != null) { ox = op.X; oy = op.Y; } }
            var mode = o.Mode == ModoGiroPunto.Absoluto ? RotateMode.Absolute : RotateMode.Relative;
            var res = Transform.Rotate(pts, ox, oy, o.Angle, mode, o.Reference);
            var after = Apply(pts, res);
            var P = Frame(r, 40, 24, 0, 0);
            using (var pen = new Pen(Color.FromArgb(95, 105, 120), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                for (int i = 0; i < 4; i++) g.DrawLine(pen, P(pts[i].X, pts[i].Y), P(pts[(i + 1) % 4].X, pts[(i + 1) % 4].Y));
            using (var pen = new Pen(Color.FromArgb(0, 170, 190), 1.6f))
                for (int i = 0; i < 4; i++) g.DrawLine(pen, P(after[i].X, after[i].Y), P(after[(i + 1) % 4].X, after[(i + 1) % 4].Y));
            foreach (var p in pts) Dot(g, P(p.X, p.Y), Color.FromArgb(120, 130, 145), 2.5f);
            foreach (var p in after) { Dot(g, P(p.X, p.Y), Color.FromArgb(225, 230, 236)); Label(g, P(p.X, p.Y), p.Name, Color.FromArgb(150, 165, 180)); }
            Dot(g, P(ox, oy), Color.FromArgb(255, 205, 80), 4f);
            double turn = mode == RotateMode.Absolute ? o.Angle : o.Angle - o.Reference;
            Note(g, r, "Giro de " + F2(turn) + " gon (" + F2(turn * 0.9) + "°) en sentido horario alrededor del punto amarillo; punteado = antes.");
        }

        static void TranslatePreview(Graphics g, Rectangle r, TranslateEditOptions o)
        {
            Prepare(g, r);
            var pts = new List<EditPoint> { SP("1", 6, 6, 100), SP("2", 20, 10, 101), SP("3", 14, 20, 102) };
            double dx = o.Mode == ModoTraslado.Absoluto ? o.ToX - o.FromX : o.DX, dy = o.Mode == ModoTraslado.Absoluto ? o.ToY - o.FromY : o.DY;
            double dz = o.Mode == ModoTraslado.Absoluto ? o.ToZ - o.FromZ : o.DZ;
            var res = Transform.Translate(pts, dx, dy, dz, o.PlanimetricOnly);
            var after = Apply(pts, res);
            // Escala del dibujo: el desplazamiento se acota al área para que se vea la flecha
            double m = Math.Max(1e-9, Math.Max(Math.Abs(dx), Math.Abs(dy)));
            double k = m > 22 ? 22 / m : 1;
            var P = Frame(r, 50, 30, 0, 0);
            Func<EditPoint, double, double, PointF> Q = (p, ddx, ddy) => P(p.X + ddx * k, p.Y + ddy * k);
            using (var pen = new Pen(Color.FromArgb(95, 105, 120), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                g.DrawPolygon(pen, pts.Select(p => P(p.X, p.Y)).ToArray());
            using (var pen = new Pen(Color.FromArgb(0, 170, 190), 1.6f))
                g.DrawPolygon(pen, pts.Select(p => Q(p, dx, dy)).ToArray());
            using (var pen = new Pen(Color.FromArgb(255, 205, 80), 1.4f) { EndCap = System.Drawing.Drawing2D.LineCap.ArrowAnchor })
                g.DrawLine(pen, P(pts[0].X, pts[0].Y), Q(pts[0], dx, dy));
            for (int i = 0; i < pts.Count; i++) { Dot(g, P(pts[i].X, pts[i].Y), Color.FromArgb(120, 130, 145), 2.5f); Dot(g, Q(pts[i], dx, dy), Color.FromArgb(225, 230, 236)); Label(g, Q(pts[i], dx, dy), after[i].Name + (o.PlanimetricOnly ? "" : " z" + F2(after[i].Z)), Color.FromArgb(150, 165, 180)); }
            Note(g, r, "Desplazamiento (" + F2(dx) + ", " + F2(dy) + (o.PlanimetricOnly ? "" : ", " + F2(dz)) + ")" + (k < 1 ? " (dibujado a escala reducida)" : "") + (o.PlanimetricOnly ? "; la cota no cambia." : "."));
        }

        static void InterpolatePreview(Graphics g, Rectangle r, InterpolateEditOptions o)
        {
            Prepare(g, r);
            var a = SP("1", 6, 8, 100); var b = SP("2", 54, 26, 112);
            double v = o.Value;
            // El valor se lleva a la escala del ejemplo (60 m, 12 m de desnivel) para que siempre haya algo que ver
            var opt = new InterpolateOptions { Code = o.Code, Level = (int)o.Level };
            switch (o.Method)
            {
                case MetodoInterpolar.Numero: opt.Method = InterpMethod.Count; opt.Value = Math.Min(30, Math.Max(1, v)); break;
                case MetodoInterpolar.Distancia: opt.Method = InterpMethod.Distance; opt.Value = v; break;
                case MetodoInterpolar.IncrementoDistancia: opt.Method = InterpMethod.DistanceStep; opt.Value = Math.Max(v, 2); break;
                case MetodoInterpolar.Cota: opt.Method = InterpMethod.Elevation; opt.Value = v; break;
                case MetodoInterpolar.IncrementoCota: opt.Method = InterpMethod.ElevationStep; opt.Value = Math.Max(Math.Abs(v), 0.5); break;
                default: opt.Method = InterpMethod.Coordinates; opt.Coordinates = new List<double[]> { new[] { 20.0, 14.0 }, new[] { 38.0, 20.0 } }; break;
            }
            var res = Generate.Interpolate(new[] { a, b }, a, b, opt);
            var P = Frame(r, 60, 34, 0, 0);
            using (var pen = new Pen(Color.FromArgb(95, 105, 120), 1f)) g.DrawLine(pen, P(a.X, a.Y), P(b.X, b.Y));
            foreach (var p in new[] { a, b }) { Dot(g, P(p.X, p.Y), Color.FromArgb(225, 230, 236), 4f); Label(g, P(p.X, p.Y), p.Name + " z" + F2(p.Z), Color.FromArgb(150, 165, 180)); }
            foreach (var p in res.Added) { Dot(g, P(p.X, p.Y), Color.FromArgb(255, 205, 80)); if (res.Added.Count <= 8) Label(g, P(p.X, p.Y), "z" + F2(p.Z), Color.FromArgb(255, 205, 80), 3, 3); }
            Note(g, r, res.Warnings.Count > 0 ? res.Warnings[0] : res.Added.Count + " puntos interpolados «" + o.Code + "» entre el 1 y el 2 (ejemplo: 52 m, desnivel 12 m).");
        }

        static void GridPreview(Graphics g, Rectangle r, GridEditOptions o)
        {
            Prepare(g, r);
            // Ejemplo: esquinas (0,0)-(60,36); el intervalo se lleva a la escala del ejemplo
            double sx = Math.Max(1.5, Math.Min(60, o.StepX)), sy = Math.Max(1.5, Math.Min(36, o.StepY));
            SurfaceZ s = o.FromSurface ? (SurfaceZ)delegate (double x, double y, out double z) { z = 100 + 0.1 * x; return x <= 45; } : null;
            var res = Generate.Grid(new EditPoint[0], new PointGridOptions { Kind = o.Kind == TipoRejillaPunto.Triangular ? GridKind.Triangular : GridKind.Rectangular, X1 = 0, Y1 = 0, X2 = 60, Y2 = 36, StepX = sx, StepY = sy, Zigzag = o.Zigzag, Surface = s, ConstantZ = o.ConstantZ, Code = o.Code });
            var P = Frame(r, 60, 36, 0, 0);
            using (var pen = new Pen(Color.FromArgb(70, 80, 95), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                g.DrawRectangle(pen, P(0, 36).X, P(0, 36).Y, P(60, 0).X - P(0, 36).X, P(0, 0).Y - P(0, 36).Y);
            PointF? prev = null;
            using (var pen = new Pen(Color.FromArgb(90, 255, 205, 80), 1f))
                foreach (var p in res.Added.Take(80))
                {
                    var c = P(p.X, p.Y);
                    if (prev.HasValue) g.DrawLine(pen, prev.Value, c);
                    prev = c;
                }
            foreach (var p in res.Added.Take(80)) { var c = P(p.X, p.Y); Dot(g, c, Color.FromArgb(225, 230, 236)); if (res.Added.Count <= 30) Label(g, c, p.Name, Color.FromArgb(150, 165, 180), 3, -13); }
            Note(g, r, res.Added.Count + " puntos (" + (o.Kind == TipoRejillaPunto.Rectangular ? "rectangular" : "triangular") + (o.Zigzag ? ", en zigzag" : ", por filas") + "); el borde lejano no entra. Ejemplo de 60 × 36 m." + (res.Warnings.Count > 0 ? " " + res.Warnings[0] : ""));
        }

        static void SlopePreview(Graphics g, Rectangle r, SlopeEditOptions o)
        {
            Prepare(g, r);
            var o0 = SP("15", 20, 14, 106);
            var coords = new[] { new[] { 44.0, 14.0 }, new[] { 8.0, 14.0 }, new[] { 32.0, 30.0 }, new[] { 32.0, 4.0 } };
            var res = Generate.Slope(new[] { o0 }, o0, o.Percent, coords, new SlopeOptions { Code = o.Code, Level = (int)o.Level });
            var P = Frame(r, 56, 36, 0, 0);
            using (var pen = new Pen(Color.FromArgb(255, 205, 80), 1.4f) { EndCap = System.Drawing.Drawing2D.LineCap.ArrowAnchor })
                g.DrawLine(pen, P(o0.X, o0.Y), P(coords[0][0], coords[0][1]));
            Dot(g, P(o0.X, o0.Y), Color.FromArgb(225, 230, 236), 4f); Label(g, P(o0.X, o0.Y), "partida z" + F2(o0.Z), Color.FromArgb(150, 165, 180));
            foreach (var p in res.Added) { Dot(g, P(p.X, p.Y), Color.FromArgb(0, 170, 190)); Label(g, P(p.X, p.Y), "z" + F2(p.Z), Color.FromArgb(0, 200, 220)); }
            Note(g, r, "Pendiente " + F2(o.Percent) + " % en la dirección de la primera coordenada (flecha): sube en ese sentido, baja en el contrario y no cambia en la perpendicular.");
        }

        /// <summary>Puntos del dibujo que el comando de edición deja a la vista previa de la selección (null: se usan unos de ejemplo).</summary>
        public static List<EditPoint> SelectionSnapshot;
        public static PointGroups SelectionGroups;

        static void SelectionPreview(Graphics g, Rectangle r, PointSelectionOptions o)
        {
            Prepare(g, r);
            var all = SelectionSnapshot;
            if (all == null || all.Count == 0)
            {
                var rnd = new Random(3);
                all = Enumerable.Range(1, 40).Select(i => SP(i.ToString(), rnd.NextDouble() * 100, rnd.NextDouble() * 60, 100 + rnd.NextDouble() * 20, i % 3 == 0 ? "BT" : (i % 3 == 1 ? "LEL,CAS" : ""), "PUNTOS", i % 5)).ToList();
            }
            var warn = new List<string>();
            var chosen = new HashSet<string>();
            List<EditPoint> sel;
            try { sel = o.ToQuery(SelectionGroups, warn).Apply(all); } catch (Exception) { sel = new List<EditPoint>(); }
            foreach (var p in sel) chosen.Add((p.Tag ?? p.Name).ToString());
            double x0 = all.Min(p => p.X), x1 = all.Max(p => p.X), y0 = all.Min(p => p.Y), y1 = all.Max(p => p.Y);
            double w = Math.Max(1e-6, x1 - x0), h = Math.Max(1e-6, y1 - y0);
            var P = Frame(r, w, h, x0, y0);
            // Con muchos puntos solo se dibujan los primeros (la cuenta de abajo es la de todos)
            foreach (var p in all.Take(6000))
            {
                var c = P(p.X, p.Y);
                bool on = chosen.Contains((p.Tag ?? p.Name).ToString());
                g.FillRectangle(on ? Brushes.Gold : Brushes.DimGray, c.X - (on ? 1.8f : 1f), c.Y - (on ? 1.8f : 1f), on ? 3.6f : 2f, on ? 3.6f : 2f);
            }
            Note(g, r, sel.Count + " de " + all.Count + " puntos seleccionados (en amarillo)." + (warn.Count > 0 ? " " + warn[0] : "") + (o.Source == OrigenSeleccion.Pantalla ? " Después se designan en pantalla." : ""));
        }

    }
}
