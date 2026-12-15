using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using IMTerra.Cad;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Información añadida a las vistas previas: cotas de medida sobre el dibujo (anchos, alturas, separaciones,
    /// desplazamientos, radios), ficha con el resto de parámetros (capas, colores, decimales, opciones) y las vistas
    /// de los diálogos que no tenían (superficies, perfiles, imágenes, datos abiertos y vegetación).
    /// </summary>
    public static partial class Previews
    {
        static readonly Color DimColor = Color.FromArgb(240, 200, 90);
        static readonly Color InfoText = Color.FromArgb(205, 215, 225);
        static readonly Color Off = Color.FromArgb(110, 120, 130);

        static string M(double v) => Fmt(v, Math.Abs(v) < 10 && Math.Abs(v - Math.Round(v)) > 1e-9 ? 2 : Math.Abs(v - Math.Round(v)) > 1e-9 ? 1 : 0, true);
        static string SiNo(bool b) => b ? "sí" : "no";

        /// <summary>Cota de medida entre a y b (separada <paramref name="off"/> px), con el texto centrado.</summary>
        static void Dim(Graphics g, PointF a, PointF b, string text, float off = 0)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 2) return;
            float nx = -dy / len * off, ny = dx / len * off;
            var A = new PointF(a.X + nx, a.Y + ny); var B = new PointF(b.X + nx, b.Y + ny);
            using (var pen = new Pen(DimColor, 1f))
            {
                if (Math.Abs(off) > 0.5f)
                    using (var thin = new Pen(Color.FromArgb(120, DimColor), 1f) { DashStyle = DashStyle.Dot })
                    { g.DrawLine(thin, a, A); g.DrawLine(thin, b, B); }
                g.DrawLine(pen, A, B);
                // Marcas oblicuas en los extremos, como en los planos
                float ux = dx / len, uy = dy / len, t = 4;
                foreach (var p in new[] { A, B })
                    g.DrawLine(pen, p.X - (ux + uy) * t, p.Y - (uy - ux) * t, p.X + (ux + uy) * t, p.Y + (uy - ux) * t);
            }
            float ang = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
            if (ang > 90) ang -= 180; else if (ang < -90) ang += 180;
            Tag(g, (A.X + B.X) / 2, (A.Y + B.Y) / 2, text, DimColor, ang);
        }

        /// <summary>Rótulo pequeño con fondo, centrado en (x, y) y girado.</summary>
        static void Tag(Graphics g, float x, float y, string text, Color c, float angle = 0)
        {
            using (var f = new Font("Segoe UI", 7.5f))
            {
                var sz = g.MeasureString(text, f);
                var st = g.Save();
                g.TranslateTransform(x, y);
                g.RotateTransform(angle);
                using (var bg = new SolidBrush(Color.FromArgb(215, Background))) g.FillRectangle(bg, -sz.Width / 2, -sz.Height / 2, sz.Width, sz.Height);
                using (var b = new SolidBrush(c)) g.DrawString(text, f, b, -sz.Width / 2, -sz.Height / 2);
                g.Restore(st);
            }
        }

        [ThreadStatic] static List<string> _info;

        /// <summary>
        /// Envuelve un dibujante: una primera pasada (en memoria) recoge las líneas de la ficha; el dibujo se hace
        /// en la parte superior y la ficha en una franja propia debajo, sin tapar nada.
        /// </summary>
        static Action<Graphics, Rectangle, object> Wrap(Action<Graphics, Rectangle, object> draw) => (g, r, o) =>
        {
            var lines = new List<string>();
            _info = lines;
            try
            {
                using (var bmp = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height)))
                using (var g0 = Graphics.FromImage(bmp)) draw(g0, new Rectangle(0, 0, r.Width, r.Height), o);
            }
            catch { }
            int band = lines.Count == 0 ? 0 : Math.Min(r.Height / 2, lines.Count * 14 + 14);
            using (var b = new SolidBrush(Background)) g.FillRectangle(b, r);
            _info = new List<string>(); // en la segunda pasada se ignoran
            draw(g, new Rectangle(r.X, r.Y, r.Width, r.Height - band), o);
            _info = null;
            if (band == 0) return;
            float y = r.Bottom - band;
            using (var bg = new SolidBrush(Color.FromArgb(20, 26, 32))) g.FillRectangle(bg, r.X, y, r.Width, band);
            using (var pen = new Pen(Color.FromArgb(70, 85, 100))) g.DrawLine(pen, r.X, y, r.Right, y);
            using (var f = new Font("Segoe UI", 7.75f))
            using (var tb = new SolidBrush(InfoText))
            using (var dot = new SolidBrush(DimColor))
                for (int i = 0; i < lines.Count; i++)
                {
                    float ly = y + 7 + i * 14;
                    g.FillEllipse(dot, r.X + 8, ly + 5, 3, 3);
                    g.DrawString(lines[i], f, tb, new RectangleF(r.X + 15, ly, r.Width - 20, 14));
                }
        };

        /// <summary>Ficha de parámetros: va a la franja de debajo del dibujo (ver <see cref="Wrap"/>).</summary>
        static void Info(Graphics g, Rectangle r, bool left, params string[] lines)
        {
            var rows = lines.Where(l => !string.IsNullOrEmpty(l)).ToList();
            if (rows.Count == 0) return;
            if (_info != null) { _info.AddRange(rows); return; }
            using (var f = new Font("Segoe UI", 7.5f))
            {
                float w = rows.Max(l => g.MeasureString(l, f).Width) + 12, h = rows.Count * 13 + 8;
                float x = left ? r.Left + 6 : r.Right - w - 6, y = r.Top + 6;
                using (var bg = new SolidBrush(Color.FromArgb(200, 20, 26, 32))) g.FillRectangle(bg, x, y, w, h);
                using (var pen = new Pen(Color.FromArgb(70, 85, 100))) g.DrawRectangle(pen, x, y, w, h);
                using (var b = new SolidBrush(InfoText))
                    for (int i = 0; i < rows.Count; i++) g.DrawString(rows[i], f, b, x + 6, y + 4 + i * 13);
            }
        }

        /// <summary>Muestra de color con el nombre de la capa.</summary>
        static string Layer(string name, short? aci = null) => name + (aci.HasValue ? " (color " + aci.Value + ")" : "");

        // ======================= Información añadida a las vistas que ya existían

        static void LabelsInfo(Graphics g, Rectangle r, LabelOptions o)
        {
            float px = TextPx(o.TextHeight);
            // Altura del texto junto a la primera etiqueta visible
            float y0 = r.Top + 38 + 12f * (float)Math.Sin(0.8);
            Dim(g, new PointF(r.Left + 14, y0 - px / 2), new PointF(r.Left + 14, y0 + px / 2), "h " + M(o.TextHeight), 0);
            if (o.Mode == ModoEtiquetado.AutomaticoAlineado)
            {
                var cols = AlignedColumns(o);
                if (cols.Length > 1)
                    Dim(g, new PointF(r.Left + r.Width * cols[0], r.Bottom - 52), new PointF(r.Left + r.Width * cols[1], r.Bottom - 52), M(o.AlignSpacing) + " m", 0);
                if (o.LabelRoads)
                    using (var pen = new Pen(Color.FromArgb(150, 230, 120, 60), 2f))
                        g.DrawLine(pen, r.Left + 10, r.Bottom - 70, r.Right - 10, r.Top + 30);
            }
            else if (o.Mode == ModoEtiquetado.Automatico && o.AutoPosition == PosicionAutomatica.Intervalo)
            {
                int n = (int)Math.Max(1, Math.Min(4, Math.Round(300 / Math.Max(1, o.AutoInterval))));
                if (n > 1) Dim(g, new PointF(r.Left + r.Width * 0.5f / n, r.Bottom - 52), new PointF(r.Left + r.Width * 1.5f / n, r.Bottom - 52), M(o.AutoInterval) + " m", 0);
            }
            string mode = o.Mode == ModoEtiquetado.AutomaticoAlineado
                ? "columnas cada " + M(o.AlignSpacing) + " m" + (Math.Abs(o.AlignAngle) > 1e-9 ? " a " + M(o.AlignAngle) + "°" : " (máx. pendiente)")
                : o.Mode == ModoEtiquetado.Automatico ? (o.AutoPosition == PosicionAutomatica.Extremos ? "en los extremos" : "cada " + M(o.AutoInterval) + " m de curva") : "";
            Info(g, r, false,
                "Texto " + M(o.TextHeight) + " · " + o.Decimals + " dec. · " + (o.DecimalComma ? "coma" : "punto") + " · " + o.TextStyle,
                "Capa " + o.Layer,
                "Curvas: " + (string.IsNullOrWhiteSpace(o.CurveLayers) ? "(designar)" : o.CurveLayers) + (o.OnlyMultiplesOf > 0 ? " · múltiplos de " + M(o.OnlyMultiplesOf) : ""),
                o.BreakCurve ? "Partir curva · hueco " + M(o.GapFactor) + " × h" : o.Mask ? "Máscara · aire " + M(o.MaskGap) + " × h" : "Sin máscara ni corte",
                mode.Length > 0 ? "Modo: " + mode : "",
                o.Mode == ModoEtiquetado.AutomaticoAlineado && o.LabelRoads ? "Caminos: " + o.RoadLayers : "",
                (o.Mode == ModoEtiquetado.Automatico || o.Mode == ModoEtiquetado.AutomaticoAlineado) && o.AvoidOverlap ? "Sin solapes · desplaz. máx. " + M(o.MaxShift) + " m" : "",
                o.Mode == ModoEtiquetado.Automatico ? "Curvas de más de " + M(o.MinCurveLength) + " m" : "");
        }

        static void SpotsInfo(Graphics g, Rectangle r, SpotOptions o)
        {
            float px = TextPx(o.TextHeight, 13);
            // Primera cota: desplazamientos y ángulo
            var p = new PointF(r.Left + r.Width * 0.25f, r.Top + (r.Height - 40) * 0.3f);
            double a = -o.Angle * Math.PI / 180;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            var px1 = new PointF(p.X + c * (float)(o.OffsetX * px), p.Y + s * (float)(o.OffsetX * px));
            var py1 = new PointF(px1.X + s * (float)(o.OffsetY * px), px1.Y - c * (float)(o.OffsetY * px));
            using (var pen = new Pen(DimColor, 1f) { DashStyle = DashStyle.Dot }) { g.DrawLine(pen, p, px1); g.DrawLine(pen, px1, py1); }
            Tag(g, p.X, p.Y + 16, "desplaz. " + M(o.OffsetX) + " × " + M(o.OffsetY) + " h", DimColor);
            if (Math.Abs(o.Angle) > 1e-6)
                using (var pen = new Pen(DimColor, 1f))
                {
                    g.DrawArc(pen, p.X - 26, p.Y - 26, 52, 52, -(float)o.Angle, (float)o.Angle);
                    Tag(g, p.X + 34, p.Y - 8, M(o.Angle) + "°", DimColor);
                }
            // Segunda cota: radio de ajuste (cotas exactas, solapes)
            var q = new PointF(r.Left + r.Width * 0.62f, r.Top + (r.Height - 40) * 0.52f);
            float k = px / (float)Math.Max(0.01, o.TextHeight);
            float rad = (float)Math.Min(r.Width / 4.0, Math.Max(6, o.AdjustRadius * k));
            if (o.AvoidExact || o.AvoidOverlap)
            {
                using (var pen = new Pen(Color.FromArgb(150, DimColor), 1f) { DashStyle = DashStyle.Dash })
                    g.DrawEllipse(pen, q.X - rad, q.Y - rad, 2 * rad, 2 * rad);
                Dim(g, q, new PointF(q.X, q.Y + rad), "ajuste " + M(o.AdjustRadius) + " m", 0);
            }
            // Rejilla en miniatura: separación y variación aleatoria
            var box = new RectangleF(r.Left + 10, r.Bottom - 120, 92, 74);
            using (var bg = new SolidBrush(Color.FromArgb(160, 20, 26, 32))) g.FillRectangle(bg, box);
            var rnd = new Random(3);
            float step = 22, jit = (float)Math.Min(step / 2, o.GridJitter / Math.Max(0.1, o.GridSpacing) * step);
            using (var b = new SolidBrush(LayerColor(o.Layer, Color.White)))
                for (float gx = box.Left + 12; gx < box.Right - 4; gx += step)
                    for (float gy = box.Top + 12; gy < box.Bottom - 10; gy += step)
                    {
                        double ra = rnd.NextDouble() * 2 * Math.PI, rr = Math.Sqrt(rnd.NextDouble()) * jit;
                        g.FillRectangle(b, gx + (float)(Math.Cos(ra) * rr) - 1.5f, gy + (float)(Math.Sin(ra) * rr) - 1.5f, 3, 3);
                    }
            Dim(g, new PointF(box.Left + 12, box.Bottom - 6), new PointF(box.Left + 12 + step, box.Bottom - 6), "rejilla " + M(o.GridSpacing) + " m", 0);
            Info(g, r, false,
                "Texto " + M(o.TextHeight) + " · " + o.Decimals + " dec. · " + o.TextStyle,
                "Capa " + o.Layer + " · marcador " + o.Marker + (o.Marker == Marcador.Cruz || o.Marker == Marcador.Circulo ? " " + M(o.MarkerSize) + " m" : ""),
                o.Mask ? "Máscara · aire " + M(o.MaskGap) + " × h" : "Sin máscara",
                o.AvoidExact ? "Evita cotas exactas (928.00 → 928.37)" : "Admite cotas exactas",
                o.AvoidOverlap ? "No pisa textos" : "",
                o.GridJitter > 0 ? "Rejilla con variación ±" + M(o.GridJitter) + " m" : "",
                "Zona/Auto: pend. ≤ " + M(o.AutoMaxSlope) + " % · sep. " + M(o.AutoSpacing) + " m · máx. " + o.AutoMaxCount,
                o.AutoRoads ? "Pistas: ≤ " + M(o.AutoRoadMaxSlope) + " % · ancho ≥ " + M(o.AutoRoadWidth) + " m" : "Sin pistas");
        }

        static void TrackInfo(Graphics g, Rectangle r, TrackSettings o)
        {
            TrackEdges e;
            try { e = TrackSample(o); } catch { return; }
            var all = e.Left.Concat(e.Right).Concat(e.Axis).ToList();
            double minX = all.Min(p => p.X), maxX = all.Max(p => p.X), minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
            var area = new RectangleF(r.Left + 14, r.Top + 30, r.Width - 28, r.Height - 76);
            float s = (float)Math.Min(area.Width / (maxX - minX), area.Height / (maxY - minY));
            float ox = area.Left + (area.Width - (float)(maxX - minX) * s) / 2, oy = area.Top + (area.Height + (float)(maxY - minY) * s) / 2;
            PointF P(double x, double y) => new PointF(ox + (float)(x - minX) * s, oy - (float)(y - minY) * s);
            // Ancho en el tramo recto
            int i = Math.Min(e.Left.Count, e.Right.Count) / 8;
            if (i < e.Left.Count && i < e.Right.Count)
                Dim(g, P(e.Left[i].X, e.Left[i].Y), P(e.Right[i].X, e.Right[i].Y), M(o.DefaultWidth) + " m", 0);
            // Banda de búsqueda de bordes (ancho máximo)
            using (var pen = new Pen(Color.FromArgb(80, 200, 200, 200), 1f) { DashStyle = DashStyle.Dot })
            {
                g.DrawLine(pen, P(-30, -10 + o.MaxWidth / 2), P(10, -10 + o.MaxWidth / 2));
                g.DrawLine(pen, P(-30, -10 - o.MaxWidth / 2), P(10, -10 - o.MaxWidth / 2));
            }
            Tag(g, P(-20, -10 - o.MaxWidth / 2).X, P(-20, -10 - o.MaxWidth / 2).Y, "búsqueda ±" + M(o.MaxWidth / 2) + " m", Off);
            // Radio de giro cerrado: círculo en el centro de la herradura
            var c = P(15, 0);
            float rad = (float)(o.TightRadius * s);
            using (var pen = new Pen(Color.FromArgb(130, DimColor), 1f) { DashStyle = DashStyle.Dash })
                g.DrawEllipse(pen, c.X - rad, c.Y - rad, 2 * rad, 2 * rad);
            Tag(g, c.X, c.Y - rad - 6, "giro cerrado R " + M(o.TightRadius) + " m", DimColor);
            Info(g, r, false,
                "Pendiente ≤ " + M(o.MaxSlope) + " % · ancho " + M(o.MinWidth) + "–" + M(o.MaxWidth) + " m",
                "Talud " + M(o.EdgeSlope) + " % · escalón " + M(o.EdgeHeight) + " m",
                o.UseImage ? "Ortofoto: diferencia de color " + M(o.ColorDistance) : "Sin ortofoto",
                "Perfiles cada " + M(o.Step) + " m · suavizado " + M(o.WidthSmoothing) + " m",
                o.CurveWidening ? "Sobreancho (vehículo " + M(o.VehicleLength) + " m)" : "Sin sobreancho",
                "Bordes: " + o.Sides + (o.SnapDistance > 0 ? " · unión " + M(o.SnapDistance) + " m" : ""),
                "Capa " + Layer(o.LayerEdges, o.ColorEdges),
                o.ClassifySurface ? "Asfalto en " + Layer(o.LayerPaved, o.ColorPaved) : "",
                o.DrawAxis ? "Eje en " + o.LayerAxis : "",
                "Tolerancia " + M(o.Simplify) + " m" + (o.AvoidExisting ? " · sin duplicar" : ""));
        }

        static void PointsInfo(Graphics g, Rectangle r, PointDrawOptions o)
        {
            float px = TextPx(o.TextHeight, 26);
            var p = new PointF(r.Left + r.Width * 0.52f, r.Top + (r.Height - 40) * 0.5f);
            Dim(g, new PointF(p.X - 14, p.Y - 0.4f * px - px * 1.1f), new PointF(p.X - 14, p.Y - 0.4f * px - px * 0.1f), "h " + M(o.TextHeight), 0);
            Info(g, r, false,
                "Capa " + o.Layer,
                "Texto " + M(o.TextHeight) + " · cota con " + o.DecimalsZ + " dec.",
                "Atributos: " + string.Join(", ", new[] { o.ShowName ? "nombre" : null, o.ShowZ ? "cota" : null, o.ShowCode ? "código" : null }.Where(v => v != null)),
                o.Draw3D ? "Puntos en 3D (a su cota)" : "Puntos en Z = 0",
                "Importar: " + (o.Operation == OperacionImportar.Anadir ? "añadir" : (o.Operation == OperacionImportar.Mezclar ? "mezclar: solo los puntos con nombre y coordenadas nuevos" : "reemplazar la capa")) + (string.IsNullOrEmpty(o.NamePrefix) ? "" : " · prefijo «" + o.NamePrefix + "»"),
                (o.ZFromSurface ? "Z de la superficie si falta" : "") + (o.ZoomAfter ? (o.ZFromSurface ? " · " : "") + "zoom al final" : ""));
        }

        static void ContoursInfo(Graphics g, Rectangle r, ContourOptions o)
        {
            int count = 12;
            float y1 = r.Bottom - 50, y2 = r.Bottom - 50 - (r.Height - 80) / (float)(count - 1);
            Dim(g, new PointF(r.Left + 22, y1), new PointF(r.Left + 22, y2), M(o.Interval) + " m", 0);
            Info(g, r, false,
                "Normales " + M(o.Interval) + " m en " + Layer(o.LayerNormal, o.ColorNormal),
                "Directoras " + M(o.MasterInterval) + " m en " + Layer(o.LayerMaster, o.ColorMaster),
                o.AutoRange ? "Rango: toda la superficie" : "Rango " + M(o.MinZ) + " – " + M(o.MaxZ),
                "Como " + (o.Entity == EntidadCurva.Polilinea ? "polilínea a su cota" : "polilínea 3D"),
                o.MinLength > 0 ? "Se descartan curvas de menos de " + M(o.MinLength) + " m" : "",
                o.CleanLayers ? "Se borran antes las curvas de esas capas" : "");
        }

        // ======================= Vistas nuevas

        /// <summary>Triangulación de muestra: lados largos y triángulos planos eliminados según las opciones.</summary>
        static void SurfaceCreate(Graphics g, Rectangle r, SurfaceCreateOptions o)
        {
            Prepare(g, r);
            var rnd = new Random(11);
            var pts = new List<XYZ>();
            for (int i = 0; i < 26; i++) pts.Add(new XYZ(rnd.NextDouble() * 100, rnd.NextDouble() * 120, Math.Round(500 + rnd.NextDouble() * 4)));
            for (int i = 0; i < 4; i++) pts.Add(new XYZ(150 + i * 6, 20 + i * 25, 502)); // puntos sueltos lejanos
            var coords = new double[pts.Count * 2];
            for (int i = 0; i < pts.Count; i++) { coords[2 * i] = pts[i].X; coords[2 * i + 1] = pts[i].Y; }
            var d = new Delaunator(coords);
            var area = new RectangleF(r.Left + 14, r.Top + 40, r.Width - 28, r.Height - 90);
            float s = Math.Min(area.Width / 180f, area.Height / 125f);
            PointF P(XYZ p) => new PointF(area.Left + (float)p.X * s, area.Bottom - (float)p.Y * s);
            int removed = 0, flat = 0;
            for (int t = 0; t < d.Triangles.Length; t += 3)
            {
                var a = pts[d.Triangles[t]]; var b = pts[d.Triangles[t + 1]]; var c = pts[d.Triangles[t + 2]];
                double lmax = Math.Max(Dist(a, b), Math.Max(Dist(b, c), Dist(c, a)));
                bool longEdge = o.MaxEdgeLength > 0 && lmax > o.MaxEdgeLength;
                bool isFlat = o.RemoveFlat && a.Z == b.Z && b.Z == c.Z;
                var poly = new[] { P(a), P(b), P(c) };
                if (longEdge || isFlat)
                {
                    if (longEdge) removed++; else flat++;
                    using (var pen = new Pen(Color.FromArgb(120, 230, 80, 80), 1f) { DashStyle = DashStyle.Dot }) g.DrawPolygon(pen, poly);
                    continue;
                }
                using (var b2 = new SolidBrush(Color.FromArgb(40, 0, 170, 190))) g.FillPolygon(b2, poly);
                using (var pen = new Pen(Color.FromArgb(0, 170, 190), 1f)) g.DrawPolygon(pen, poly);
            }
            using (var b = new SolidBrush(Color.White)) foreach (var p in pts) { var q = P(p); g.FillRectangle(b, q.X - 1.5f, q.Y - 1.5f, 3, 3); }
            // Roturas, contorno e islas de ejemplo
            if (!string.IsNullOrWhiteSpace(o.BreakLayers))
                using (var pen = new Pen(Color.FromArgb(255, 160, 40), 2f)) g.DrawLine(pen, P(new XYZ(10, 15, 0)), P(new XYZ(95, 100, 0)));
            if (!string.IsNullOrWhiteSpace(o.ContourLayer))
                using (var pen = new Pen(Color.FromArgb(0, 200, 255), 2f) { DashStyle = DashStyle.Dash })
                    g.DrawPolygon(pen, new[] { P(new XYZ(5, 5, 0)), P(new XYZ(105, 5, 0)), P(new XYZ(105, 115, 0)), P(new XYZ(5, 115, 0)) });
            if (!string.IsNullOrWhiteSpace(o.IslandLayers))
                using (var pen = new Pen(Color.FromArgb(255, 80, 200), 2f))
                    g.DrawPolygon(pen, new[] { P(new XYZ(40, 50, 0)), P(new XYZ(65, 50, 0)), P(new XYZ(65, 75, 0)), P(new XYZ(40, 75, 0)) });
            // Lado máximo como referencia
            if (o.MaxEdgeLength > 0)
                Dim(g, new PointF(area.Left, area.Top - 8), new PointF(area.Left + (float)Math.Min(o.MaxEdgeLength, 170) * s, area.Top - 8), "lado máx. " + M(o.MaxEdgeLength) + " m", 0);
            Info(g, r, false,
                o.MaxEdgeLength > 0 ? removed + " triángulos de lado > " + M(o.MaxEdgeLength) + " m fuera" : "Sin límite de lado",
                o.RemoveFlat ? "Triángulos planos fuera (" + flat + ")" : "Se conservan los planos",
                "Duplicados a menos de " + Fmt(o.DuplicateTolerance, 3, true) + " m",
                o.Densify > 0 ? "Polilíneas densificadas cada " + M(o.Densify) + " m" : "Polilíneas: sólo vértices",
                "Arcos cada " + M(o.ArcStep) + " m" + (o.MinVertexDistance > 0 ? " · vértices ≥ " + M(o.MinVertexDistance) + " m" : ""),
                string.IsNullOrWhiteSpace(o.BreakLayers) ? "Sin líneas de rotura" : "Roturas (naranja): " + o.BreakLayers + (o.IncludeBreakVertices ? "" : " · solo sobre puntos"),
                string.IsNullOrWhiteSpace(o.ContourLayer) ? "Sin contorno" : "Contorno (cian): capa " + o.ContourLayer,
                string.IsNullOrWhiteSpace(o.IslandLayers) ? "Sin islas" : "Islas (magenta): " + o.IslandLayers,
                "Al terminar: " + o.Draw);
            Note(g, r, "Rojo punteado: triángulos que se eliminan con estas opciones.");
        }

        static double Dist(XYZ a, XYZ b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        /// <summary>Representación de la superficie según el modo (caras, líneas, contorno) y el paso de malla.</summary>
        static void SurfaceDraw(Graphics g, Rectangle r, SurfaceDrawOptions o)
        {
            Prepare(g, r);
            var color = LayerColor(o.Layer, Color.FromArgb(0, 170, 190));
            var area = new RectangleF(r.Left + 20, r.Top + 60, r.Width - 40, r.Height - 120);
            int n = 10, step = Math.Max(1, o.GridStep);
            PointF P(int i, int j) => new PointF(area.Left + area.Width * i / n + j * 4, area.Top + area.Height * j / n + (float)Math.Sin(i * 0.7 + j * 0.4) * 4);
            if (o.Mode == DibujoSuperficie.Nada) { Tag(g, area.Left + area.Width / 2, area.Top + area.Height / 2, "No se dibuja: sólo superficie actual", InfoText); }
            else if (o.Mode == DibujoSuperficie.Contorno)
            {
                var outline = new List<PointF>();
                for (int i = 0; i <= n; i++) outline.Add(P(i, 0));
                for (int j = 1; j <= n; j++) outline.Add(P(n, j));
                for (int i = n - 1; i >= 0; i--) outline.Add(P(i, n));
                for (int j = n - 1; j > 0; j--) outline.Add(P(0, j));
                using (var pen = new Pen(color, 1.8f)) g.DrawPolygon(pen, outline.ToArray());
            }
            else
                for (int i = 0; i < n; i += step)
                    for (int j = 0; j < n; j += step)
                    {
                        int i2 = Math.Min(n, i + step), j2 = Math.Min(n, j + step);
                        var t1 = new[] { P(i, j), P(i2, j), P(i2, j2) };
                        var t2 = new[] { P(i, j), P(i2, j2), P(i, j2) };
                        if (o.Mode == DibujoSuperficie.Triangulos)
                        {
                            int shade = 40 + ((i + j) * 7) % 50;
                            using (var b = new SolidBrush(Color.FromArgb(shade, color))) { g.FillPolygon(b, t1); g.FillPolygon(b, t2); }
                        }
                        using (var pen = new Pen(color, 1f)) { g.DrawPolygon(pen, t1); g.DrawPolygon(pen, t2); }
                    }
            Info(g, r, false,
                "Modo: " + o.Mode,
                "Capa " + o.Layer + (o.CleanLayer ? " (se limpia antes)" : ""),
                "Mallas: 1 de cada " + Math.Max(1, o.GridStep) + " celdas",
                "Aviso a partir de " + o.MaxFaces.ToString("N0") + " caras");
            Note(g, r, o.GridStep > 1 ? "Con paso de malla las celdas se agrupan: menos entidades en modelos grandes." : "Malla completa (una cara por celda).");
        }

        /// <summary>Perfil longitudinal de muestra con exageración, plano de comparación, escala y guitarra.</summary>
        static void LongProfile(Graphics g, Rectangle r, LongProfileOptions o)
        {
            Prepare(g, r);
            double len = 400, pk0 = o.StartPk;
            Func<double, double> zf = d => 512 + 6 * Math.Sin(d / 70) + 3 * Math.Sin(d / 23);
            double zmin = 500, datum = o.AutoDatum ? Math.Floor((zmin) / Math.Max(1, o.ZTick)) * Math.Max(1, o.ZTick) : o.Datum;
            var area = new RectangleF(r.Left + 46, r.Top + 30, r.Width - 60, r.Height * 0.42f);
            float sx = area.Width / (float)len;
            float sz = Math.Min(area.Height / 25f * (float)Math.Max(0.2, o.Exaggeration) / 10f, area.Height / 8f) * 1;
            PointF P(double d, double z) => new PointF(area.Left + (float)d * sx, area.Bottom - (float)(z - datum) * sz);
            // Rejilla y escala de cotas
            using (var pen = new Pen(Color.FromArgb(60, 200, 200, 200), 1f) { DashStyle = DashStyle.Dot })
            using (var f = new Font("Segoe UI", 7f))
            using (var b = new SolidBrush(InfoText))
                for (double z = datum; P(0, z).Y > area.Top - 2; z += Math.Max(0.1, o.ZTick))
                {
                    var p = P(0, z);
                    if (o.DrawGrid) g.DrawLine(pen, area.Left, p.Y, area.Right, p.Y);
                    g.DrawString(Fmt(z, 0, false), f, b, r.Left + 4, p.Y - 6);
                }
            using (var pen = new Pen(Color.FromArgb(160, 160, 170), 1f)) g.DrawLine(pen, P(0, datum), P(len, datum));
            Tag(g, area.Right - 40, P(0, datum).Y + 8, "PC " + M(datum), InfoText);
            // Terreno, segunda superficie y ordenadas
            var terr = Enumerable.Range(0, 81).Select(k => P(k * len / 80, zf(k * len / 80))).ToArray();
            using (var pen = new Pen(Color.FromArgb(240, 140, 60), 1.8f)) g.DrawLines(pen, terr);
            if (!string.IsNullOrWhiteSpace(o.SecondSurface))
                using (var pen = new Pen(Color.FromArgb(120, 200, 255), 1.4f) { DashStyle = DashStyle.Dash })
                    g.DrawLines(pen, Enumerable.Range(0, 81).Select(k => P(k * len / 80, zf(k * len / 80) - 2 - Math.Sin(k / 9.0))).ToArray());
            // Guitarra
            float gy = area.Bottom + 18, rowH = 16;
            var rows = new List<string> { "Cota", "Dist." };
            if (o.PartialDistances) rows.Add("Parciales");
            using (var f = new Font("Segoe UI", 7f))
            using (var b = new SolidBrush(InfoText))
            using (var pen = new Pen(Color.FromArgb(120, 130, 140), 1f))
            {
                for (int i = 0; i <= rows.Count; i++) g.DrawLine(pen, r.Left + 4, gy + i * rowH, area.Right, gy + i * rowH);
                for (int i = 0; i < rows.Count; i++) g.DrawString(rows[i], f, b, r.Left + 4, gy + i * rowH + 2);
                double li = Math.Max(1, o.LabelInterval);
                // Como mucho 6 rótulos en la muestra para que se lean
                double every = Math.Max(li, len / 6);
                for (double dd = 0; dd <= len + 1e-6; dd += every)
                {
                    var p = P(dd, zf(dd));
                    if (o.DrawOrdinates) using (var op = new Pen(Color.FromArgb(70, 200, 200, 200))) g.DrawLine(op, p.X, p.Y, p.X, gy);
                    if (p.X < area.Left + 6) continue; // la primera columna es la de los títulos
                    g.DrawString(Fmt(zf(dd), 1, false), f, b, p.X - 12, gy + 2);
                    double pk = pk0 + dd;
                    g.DrawString(o.PkFormat ? string.Format("{0}+{1:000}", (int)(pk / 1000), pk % 1000) : Fmt(pk, 0, false), f, b, p.X - 10, gy + rowH + 2);
                    if (o.PartialDistances) g.DrawString(Fmt(every, 0, false), f, b, p.X - 22, gy + 2 * rowH + 2);
                }
                if (o.LabelVertices)
                    using (var vp = new Pen(Color.FromArgb(200, 120, 255), 1f))
                        foreach (double vd in new[] { 130.0, 270.0 }) { var p = P(vd, zf(vd)); g.DrawLine(vp, p.X, area.Top, p.X, gy); }
                // Cruce con otra línea: vertical desde el plano de comparación con su rótulo
                if (o.MarkOtherAxes || !string.IsNullOrWhiteSpace(o.MarkLayers))
                {
                    double md = 0.82 * len;
                    var p = P(md, zf(md));
                    var mc = Color.FromArgb(255, 90, 200);
                    using (var mp = new Pen(mc, 1.3f)) g.DrawLine(mp, p.X, gy, p.X, p.Y - 12);
                    string lab = (!string.IsNullOrWhiteSpace(o.MarkLayers) ? LayerListEditor.SplitLayers(o.MarkLayers)[0] : o.NamePrefix + "2")
                        + (o.MarkDetails ? "  PK " + Fmt(pk0 + md, 0, false) : "");
                    var st = g.Save();
                    using (var mb = new SolidBrush(mc))
                    {
                        g.TranslateTransform(p.X - 2, gy - 4);
                        g.RotateTransform(-90);
                        g.DrawString(lab, f, mb, 0, -12);
                    }
                    g.Restore(st);
                }
            }
            Info(g, r, false,
                o.Source == OrigenTerreno.Curvas ? "Terreno: curvas de nivel (" + o.ContourLayers + "), por sus cruces" : "Terreno: superficie actual",
                "Exageración ×" + M(o.Exaggeration) + " · rótulos cada " + M(o.LabelInterval) + " m",
                o.AutoDatum ? "Plano de comparación automático" : "Plano de comparación " + M(o.Datum),
                "Escala de cotas cada " + M(o.ZTick) + " m" + (o.DrawGrid ? " con rejilla" : ""),
                "Muestreo " + (o.SampleInterval > 0 ? M(o.SampleInterval) + " m" : "en vértices") + (o.IncludeBreaks ? " + cambios de pendiente" : ""),
                "Texto " + M(o.TextHeight) + " · " + o.TextStyle + " · capas " + o.LayerPrefix + "-*",
                "PK inicial " + M(o.StartPk) + (o.PkFormat ? " (0+000)" : "") + (o.ExportCsv ? " · CSV" : ""),
                "Sentido: " + EnumDisplayConverter.Text(o.Direction),
                "Cruces: " + (o.MarkOtherAxes ? "otros perfiles" : "") + (o.MarkOtherAxes && !string.IsNullOrWhiteSpace(o.MarkLayers) ? " + " : "")
                    + (string.IsNullOrWhiteSpace(o.MarkLayers) ? (o.MarkOtherAxes ? "" : "ninguno") : "capas " + o.MarkLayers) + (o.MarkDetails ? " (con PK y cota)" : ""));
            Note(g, r, (string.IsNullOrWhiteSpace(o.SecondSurface) ? "" : "Azul discontinuo: segunda superficie. ") + (o.LabelVertices ? "Violeta: vértices del eje rotulados." : ""));
        }

        /// <summary>Planta del eje con los transversales y el cuadro de secciones en columnas.</summary>
        static void Cross(Graphics g, Rectangle r, CrossOptions o)
        {
            Prepare(g, r);
            var area = new RectangleF(r.Left + 16, r.Top + 40, r.Width - 32, r.Height * 0.45f);
            double len = 300;
            float s = area.Width / (float)len;
            Func<double, PointF> Ax = d => new PointF(area.Left + (float)d * s, area.Top + area.Height / 2 + 18 * (float)Math.Sin(d / 60));
            using (var pen = new Pen(Color.FromArgb(230, 80, 80), 1.6f)) g.DrawLines(pen, Enumerable.Range(0, 61).Select(k => Ax(k * len / 60)).ToArray());
            var stations = new List<double>();
            if (o.IncludeEnds) stations.Add(0);
            for (double d = o.Interval > 0 ? o.Interval : len; d < len; d += Math.Max(1, o.Interval)) stations.Add(d);
            if (o.IncludeEnds) stations.Add(len);
            if (o.IncludeVertices) { stations.Add(110); stations.Add(205); }
            using (var pen = new Pen(Color.FromArgb(0, 170, 190), 1f))
                foreach (double d in stations.Distinct())
                {
                    var p = Ax(d); var q = Ax(Math.Min(len, d + 1));
                    double dx = q.X - p.X, dy = q.Y - p.Y, l = Math.Sqrt(dx * dx + dy * dy);
                    float nx = (float)(-dy / l), ny = (float)(dx / l);
                    var L = new PointF(p.X - nx * (float)(o.Left * s), p.Y - ny * (float)(o.Left * s));
                    var R = new PointF(p.X + nx * (float)(o.Right * s), p.Y + ny * (float)(o.Right * s));
                    if (o.DrawPlan) g.DrawLine(pen, L, R);
                }
            if (stations.Count > 2)
            {
                var a = Ax(stations[1]); var b = Ax(stations[2]);
                Dim(g, a, b, M(o.Interval) + " m", -26);
                var p = Ax(stations[1]);
                Tag(g, p.X + 30, p.Y + (float)(o.Right * s) + 10, "izq. " + M(o.Left) + " m · der. " + M(o.Right) + " m", DimColor);
            }
            // Cuadro de secciones en columnas
            int cols = Math.Max(1, o.Columns);
            var box = new RectangleF(r.Left + 16, area.Bottom + 26, r.Width - 32, r.Bottom - area.Bottom - 70);
            float cw = box.Width / cols, ch = Math.Min(48, box.Height / 2);
            using (var pen = new Pen(Color.FromArgb(240, 140, 60), 1.2f))
            using (var frame = new Pen(Color.FromArgb(90, 100, 110), 1f))
                for (int i = 0; i < Math.Min(stations.Count, cols * 2); i++)
                {
                    float x0 = box.Left + (i % cols) * cw + 3, y0 = box.Top + (i / cols) * (ch + 8);
                    g.DrawRectangle(frame, x0, y0, cw - 6, ch);
                    var sec = Enumerable.Range(0, 11).Select(k => new PointF(x0 + 3 + k * (cw - 12) / 10f, y0 + ch / 2 + (float)(Math.Sin(k * 0.6 + i) * 6 * o.Exaggeration / Math.Max(1, o.Exaggeration) + (k - 5) * 1.5 * Math.Min(3, o.Exaggeration)))).ToArray();
                    g.DrawLines(pen, sec);
                }
            Info(g, r, false,
                o.Source == OrigenTerreno.Curvas ? "Terreno: curvas de nivel (" + o.ContourLayers + "), por sus cruces" : "Terreno: superficie actual",
                "Perfiles cada " + M(o.Interval) + " m · " + stations.Distinct().Count() + " en la muestra",
                "Ancho izq. " + M(o.Left) + " m · der. " + M(o.Right) + " m",
                "Muestreo " + M(o.SampleInterval) + " m" + (o.IncludeBreaks ? " + cambios de pendiente" : ""),
                "Cuadro en " + cols + " columnas · exageración ×" + M(o.Exaggeration),
                "Texto " + M(o.TextHeight) + " · rótulos cada " + M(o.GuitarInterval) + " m · capas " + o.LayerPrefix + "-*",
                (o.IncludeVertices ? "Con vértices del eje · " : "") + (o.IncludeEnds ? "inicio y final" : "sin extremos") + (o.ExportCsv ? " · CSV" : ""),
                string.IsNullOrWhiteSpace(o.SecondSurface) ? "" : "Segunda superficie: " + System.IO.Path.GetFileName(o.SecondSurface),
                "Sentido: " + EnumDisplayConverter.Text(o.Direction),
                string.IsNullOrWhiteSpace(o.MarkLayers) ? "" : "Cruces marcados: capas " + o.MarkLayers + (o.MarkDetails ? " (con distancia y cota)" : ""));
        }

        /// <summary>Imagen insertada: capa, orden de dibujo y líneas de referencia.</summary>
        static void ImagePreview(Graphics g, Rectangle r, ImageOptions o)
        {
            Prepare(g, r);
            var img = new RectangleF(r.Left + 30, r.Top + 70, r.Width - 60, r.Height * 0.45f);
            using (var b = new LinearGradientBrush(img, Color.FromArgb(150, 140, 110), Color.FromArgb(90, 110, 80), 30f)) g.FillRectangle(b, img);
            using (var pen = new Pen(Color.FromArgb(200, 200, 200), 1f)) g.DrawRectangle(pen, img.X, img.Y, img.Width, img.Height);
            Tag(g, img.Left + img.Width / 2, img.Top + 12, o.LayerFromFile ? "capa = nombre del fichero (orto_2026.jpg)" : "capa " + o.Layer, InfoText);
            // Dibujo encima o debajo según "enviar al fondo"
            using (var pen = new Pen(Color.FromArgb(0, 170, 190), 1.4f))
                for (int i = 0; i < 4; i++)
                {
                    var pts = Enumerable.Range(0, 30).Select(k => new PointF(r.Left + 10 + k * (r.Width - 20) / 29f, img.Top + 30 + i * 22 + 6 * (float)Math.Sin(k / 3.0 + i))).ToArray();
                    if (o.SendToBack) g.DrawLines(pen, pts);
                    else using (var hidden = new Pen(Color.FromArgb(60, 0, 170, 190), 1f) { DashStyle = DashStyle.Dot }) g.DrawLines(hidden, pts);
                }
            // Línea de referencia imagen → terreno
            using (var pen = new Pen(Color.FromArgb(255, 90, 200), 1.4f) { CustomEndCap = new AdjustableArrowCap(4, 5) })
                g.DrawLine(pen, img.Left + 40, img.Bottom - 20, img.Left + 120, img.Bottom + 40);
            Tag(g, img.Left + 140, img.Bottom + 52, "línea de referencia (" + o.RefLayer + ")", Color.FromArgb(255, 150, 220));
            Info(g, r, false,
                o.LayerFromFile ? "Capa con el nombre del fichero" : "Capa " + o.Layer,
                o.SendToBack ? "Imagen al fondo: el dibujo se ve encima" : "Imagen delante: tapa el dibujo",
                "Sin fichero de mundo: " + EnumDisplayConverter.Text(o.WithoutWorld).ToLowerInvariant(),
                "Ficheros sospechosos (tolerancia " + M(o.CheckTolerance * 100) + " %): " + (o.IgnoreChecks ? "se aplican" : "se pregunta"),
                "Georreferencia automática al enlazar: " + (o.AutoGeoref ? "activada" : "desactivada"),
                "Referencias en " + o.RefLayer);
        }

        /// <summary>Retícula: la que dibujaría el núcleo sobre una ventana girada 25°, con las medidas de las opciones.</summary>
        static void GridPreview(Graphics g, Rectangle r, GridOptions o)
        {
            Prepare(g, r);
            float k = 3.2f; // px por mm de papel
            var frame = new RectangleF(r.Left + 70, r.Top + 40, r.Width - 110, r.Height - 150);
            // GridView en "papel" con Y hacia arriba; se dibuja invirtiendo Y
            double psH = frame.Height / k, psW = frame.Width / k;
            var v = new GridView(0, 0, psW, psH, 535000, 4105000, psH * 10, 25 * Math.PI / 180);
            // Paso "redondo" con unas 4 líneas en la altura de la ventana
            double raw = v.MsH / 4, mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            double step = new[] { 1.0, 2, 5, 10 }.Select(m => m * mag).First(m => m >= raw);
            var st = o.ToStyle();
            PointF P(double x, double y) => new PointF(frame.Left + (float)((x - v.X1) * k), frame.Bottom - (float)((y - v.Y1) * k));
            GridResult res;
            using (var f = new Font("Arial", Math.Max(5f, (float)(o.TextHeight * k * 0.95))))
            {
                var gg = g;
                res = CoordinateGrid.Generate(v, step, GridEdges.Ambos, st, (s, h) => gg.MeasureString(s, f).Width / k * 0.9);
                using (var map = new SolidBrush(Color.FromArgb(48, 60, 54))) g.FillRectangle(map, frame);
                using (var pen = new Pen(Color.FromArgb(200, 200, 200), 1.2f)) g.DrawRectangle(pen, frame.X, frame.Y, frame.Width, frame.Height);
                using (var pen = new Pen(Color.FromArgb(240, 240, 240), 1.1f))
                    foreach (var l in res.Lines) g.DrawLine(pen, P(l.X1, l.Y1), P(l.X2, l.Y2));
                using (var b = new SolidBrush(Color.FromArgb(240, 240, 240)))
                    foreach (var t in res.Texts)
                    {
                        var sz = g.MeasureString(t.Text, f);
                        var p = P(t.X, t.Y);
                        float x = t.Jh == 0 ? p.X : t.Jh == 1 ? p.X - sz.Width / 2 : p.X - sz.Width;
                        float y = t.Jv == 2 ? p.Y - sz.Height / 2 : p.Y - sz.Height * 0.85f;
                        g.DrawString(t.Text, f, b, x, y);
                    }
            }
            Info(g, r, false,
                "Texto " + M(o.TextHeight) + " mm (" + o.TextStyle + ") · cruces ±" + M(o.CrossArm) + " mm",
                "Marcas: con texto " + o.TickMain.Replace(";", "/") + ", sin texto " + o.TickSmall.Replace(";", "/") + " mm (fuera/dentro)",
                "Etiquetas X / Y " + o.System + " en esquinas opuestas",
                "Capa " + o.Layer + (o.LockLayer ? " (bloqueada)" : "") + " · aviso > " + o.WarnTicks + " marcas",
                "Ejemplo: vista girada 25°, paso " + M(step) + " m");
        }

        /// <summary>Cajetín: escala numérica y rótulos de la regleta a 1:10.000 (la barra no cambia con la escala).</summary>
        static void ScaleBarPreview(Graphics g, Rectangle r, ScaleBarOptions o)
        {
            Prepare(g, r);
            var vals = ScaleBar.Values(10000);
            float x0 = r.Left + 40, y0 = r.Top + 90, w = r.Width - 80, seg = w / 5, h = 10;
            using (var f = new Font("Arial", 9f))
            using (var fb = new Font("Arial", 13f, FontStyle.Bold))
            using (var white = new SolidBrush(Color.FromArgb(235, 235, 235)))
            using (var pen = new Pen(Color.FromArgb(235, 235, 235), 1f))
            {
                var sz = g.MeasureString(vals["ESC_NUM"], fb);
                g.DrawString("ESCALA " + vals["ESC_NUM"], fb, white, x0 + w / 2 - sz.Width / 2 - 30, y0 - 50);
                for (int i = 0; i < 5; i++)
                {
                    var cell = new RectangleF(x0 + i * seg, y0, seg, h);
                    if (i % 2 == 0) g.FillRectangle(white, cell);
                    g.DrawRectangle(pen, cell.X, cell.Y, cell.Width, cell.Height);
                }
                for (int i = 0; i < 6; i++)
                {
                    string t = vals["M" + (i + 1)];
                    var ts = g.MeasureString(t, f);
                    g.DrawString(t, f, white, x0 + i * seg - ts.Width / 2, y0 + h + 4);
                }
            }
            Tag(g, x0 + w / 2, y0 + 55, "ESC_NUM, M1...M6 = atributos del bloque " + o.BlockName, InfoText);
            Info(g, r, false,
                "AE: clic en la ventana o teclear 50000, 50.000, 1:50.000",
                "Escala = alto de vista / alto en papel × " + M(o.Factor),
                "Sólo " + o.BlockName + " de la presentación actual, a la capa " + o.Layer,
                "1:500 → 0 / 2,5 / 5 / 7,5 / 10 / 12,5m");
        }

        /// <summary>Datos abiertos: edificios, parcelas y ejes del IGN con sus capas.</summary>
        static void OpenDataPreview(Graphics g, Rectangle r, OpenDataOptions o)
        {
            Prepare(g, r);
            var cb = Readable(CadUtil.AciColor(o.ColorBuildings)); var cp = Readable(CadUtil.AciColor(o.ColorParcels)); var cr = Readable(CadUtil.AciColor(o.ColorRoads));
            var area = new RectangleF(r.Left + 16, r.Top + 30, r.Width - 32, r.Height - 90);
            // Parcelas
            var rnd = new Random(5);
            if (o.Parcels)
                using (var pen = new Pen(cp, 1f))
                using (var f = new Font("Segoe UI", 6.5f))
                using (var b = new SolidBrush(cp))
                    for (int i = 0; i < 3; i++)
                        for (int j = 0; j < 3; j++)
                        {
                            var cell = new RectangleF(area.Left + i * area.Width / 3, area.Top + j * area.Height / 3, area.Width / 3, area.Height / 3);
                            g.DrawRectangle(pen, cell.X, cell.Y, cell.Width, cell.Height);
                            if (o.LabelParcels) g.DrawString("04066A0050" + (i * 3 + j), f, b, cell.X + 4, cell.Bottom - 12);
                        }
            // Edificios
            if (o.Buildings)
                using (var pen = new Pen(cb, 1.6f))
                using (var fill = new SolidBrush(Color.FromArgb(50, cb)))
                    for (int k = 0; k < 7; k++)
                    {
                        float x = area.Left + 20 + (float)rnd.NextDouble() * (area.Width - 70), y = area.Top + 20 + (float)rnd.NextDouble() * (area.Height - 70);
                        float w = 18 + (float)rnd.NextDouble() * 26, h = 14 + (float)rnd.NextDouble() * 20;
                        var poly = new[] { new PointF(x, y), new PointF(x + w, y + 4), new PointF(x + w - 3, y + h), new PointF(x - 2, y + h - 4) };
                        g.FillPolygon(fill, poly); g.DrawPolygon(pen, poly);
                    }
            // Eje de vial
            if (o.Roads)
                using (var pen = new Pen(cr, 2f) { DashStyle = DashStyle.DashDot })
                    g.DrawCurve(pen, new[] { new PointF(area.Left, area.Bottom - 20), new PointF(area.Left + area.Width * 0.4f, area.Top + area.Height * 0.55f), new PointF(area.Right, area.Top + 20) });
            Info(g, r, false,
                o.Buildings ? "Edificios → " + Layer(o.LayerBuildings, o.ColorBuildings) : "Sin edificios",
                o.Parcels ? "Parcelas → " + Layer(o.LayerParcels, o.ColorParcels) + (o.LabelParcels ? " con referencia" : "") : "Sin parcelas",
                o.Roads ? "Ejes IGN → " + Layer(o.LayerRoads, o.ColorRoads) : "Sin viales",
                "Sistema " + o.Epsg + " · " + (o.SkipExisting ? "sin duplicar lo importado" : "importa todo"));
            Note(g, r, "Fuentes: D. G. del Catastro; © IGN (CC BY 4.0). Los ejes del IGN van generalizados (5–15 m).");
        }

        /// <summary>Vegetación: sección con el MDS, el terreno y la altura mínima; planta con árboles y zona verde.</summary>
        static void VegetationPreview(Graphics g, Rectangle r, VegetationOptions o)
        {
            Prepare(g, r);
            // Sección: terreno + copas
            var sec = new RectangleF(r.Left + 16, r.Top + 40, r.Width - 32, r.Height * 0.32f);
            float sx = sec.Width / 60f, sz = sec.Height / 14f;
            PointF P(double x, double z) => new PointF(sec.Left + (float)x * sx, sec.Bottom - (float)z * sz);
            Func<double, double> ground = x => 1 + 0.04 * x;
            double[] tx = { 12, 28, 31.5, 47 }, th = { 7, 5, 3.2, 1.4 }, tr = { 3, 2.4, 1.8, 1.2 };
            Func<double, double> dsm = x => { double z = ground(x); for (int i = 0; i < tx.Length; i++) { double d = Math.Abs(x - tx[i]); if (d < tr[i]) z = Math.Max(z, ground(x) + th[i] * Math.Cos(d / tr[i] * Math.PI / 2)); } return z; };
            using (var pen = new Pen(Color.FromArgb(160, 120, 70), 1.6f)) g.DrawLines(pen, Enumerable.Range(0, 121).Select(k => P(k * 0.5, ground(k * 0.5))).ToArray());
            using (var pen = new Pen(Color.FromArgb(90, 200, 90), 1.6f)) g.DrawLines(pen, Enumerable.Range(0, 121).Select(k => P(k * 0.5, dsm(k * 0.5))).ToArray());
            using (var pen = new Pen(Color.FromArgb(160, DimColor), 1f) { DashStyle = DashStyle.Dash })
                g.DrawLines(pen, Enumerable.Range(0, 121).Select(k => P(k * 0.5, ground(k * 0.5) + o.MinTreeHeight)).ToArray());
            Tag(g, P(55, ground(55) + o.MinTreeHeight).X, P(55, ground(55) + o.MinTreeHeight).Y - 7, "mín. " + M(o.MinTreeHeight) + " m", DimColor);
            Dim(g, P(28, ground(28) + 5.6), P(31.5, ground(31.5) + 5.6), "sep. " + M(o.MinTreeSpacing) + " m", 0);
            Tag(g, sec.Left + 60, sec.Top - 10, "Sección: MDS (verde) y terreno (marrón)", InfoText);
            // Planta: árboles detectados (los que pasan las reglas) y zona verde
            var plan = new RectangleF(r.Left + 16, sec.Bottom + 30, r.Width - 32, r.Bottom - sec.Bottom - 80);
            var colorT = LayerColor(o.LayerTrees, Readable(CadUtil.AciColor(o.ColorTrees)));
            var colorZ = Readable(CadUtil.AciColor(o.ColorZones));
            if (o.DrawZones)
            {
                var zone = new[] { new PointF(plan.Left + 10, plan.Top + plan.Height * 0.55f), new PointF(plan.Left + plan.Width * 0.35f, plan.Top + plan.Height * 0.4f), new PointF(plan.Left + plan.Width * 0.45f, plan.Bottom - 6), new PointF(plan.Left + 16, plan.Bottom - 4) };
                using (var pen = new Pen(colorZ, 1.4f)) g.DrawPolygon(pen, zone);
                if (o.HatchZones) using (var hb = new HatchBrush(HatchStyle.SmallConfetti, Color.FromArgb(140, colorZ), Color.Transparent)) g.FillPolygon(hb, zone);
            }
            if (o.DrawTrees)
                for (int i = 0; i < tx.Length; i++)
                {
                    bool tree = th[i] >= o.MinTreeHeight && (i == 0 || Math.Abs(tx[i] - tx[i - 1]) >= o.MinTreeSpacing || th[i - 1] < o.MinTreeHeight);
                    float cx = plan.Left + plan.Width * 0.3f + (float)tx[i] * plan.Width / 90f, cy = plan.Top + plan.Height * (0.3f + 0.12f * i);
                    float rad = (float)(o.ScaleByCrown ? tr[i] * plan.Width / 90f * 1.6 : Math.Max(4, o.FixedScale * 6));
                    if (!tree)
                    {
                        using (var pen = new Pen(Off, 1f) { DashStyle = DashStyle.Dot }) g.DrawEllipse(pen, cx - rad, cy - rad, 2 * rad, 2 * rad);
                        continue;
                    }
                    using (var pen = new Pen(colorT, 1.4f))
                    {
                        // Copa lobulada como el bloque ITCP_ARBOL
                        var lobes = Enumerable.Range(0, 17).Select(k => { double a = k * Math.PI / 8; double rr = rad * (k % 2 == 0 ? 0.88 : 1.0); return new PointF(cx + (float)(Math.Cos(a) * rr), cy + (float)(Math.Sin(a) * rr)); }).ToArray();
                        g.DrawCurve(pen, lobes);
                        for (int k = 0; k < 6; k++) { double a = k * Math.PI / 3 + 0.3; g.DrawLine(pen, cx, cy, cx + (float)(Math.Cos(a) * rad * 0.55), cy + (float)(Math.Sin(a) * rad * 0.55)); }
                    }
                }
            Info(g, r, false,
                "Árbol: altura ≥ " + M(o.MinTreeHeight) + " m · separación ≥ " + M(o.MinTreeSpacing) + " m",
                "Verde: " + (o.GreenThreshold > 0 ? "umbral " + M(o.GreenThreshold) : "umbral automático (Otsu)") + " · celda " + M(o.Resolution) + " m",
                o.DrawTrees ? "Bloque " + (string.IsNullOrWhiteSpace(o.BlockName) ? "(el más usado en la capa)" : o.BlockName) + " en " + o.LayerTrees : "Sin árboles",
                o.DrawTrees ? (o.ScaleByCrown ? "Escalado al radio de la copa" : "Escala fija " + M(o.FixedScale)) + (o.Draw3D ? " · a su cota" : "") + (o.AvoidExisting ? " · sin repetir" : "") : "",
                o.DrawZones ? "Zonas ≥ " + M(o.MinZoneArea) + " m² en " + Layer(o.LayerZones, o.ColorZones) + (o.HatchZones ? " sombreadas" : "") : "Sin zonas verdes");
            Note(g, r, "Punteado gris: copas que no llegan a árbol con estas opciones (bajas o demasiado juntas).");
        }
    }
}
