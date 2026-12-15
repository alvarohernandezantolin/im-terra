using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Herramienta activa del visor del editor de perfiles (spec 037b, RF-14).</summary>
    public enum ProfileTool { Select, Insert, DeleteVertex, DeleteRange, DeleteWindow, Draw, Merge, FastMerge, Measure, MeasureXY, ZoomWindow }

    /// <summary>
    /// Visor y editor gráfico de un corte (spec 037b, RF-13 y RF-14): dibuja la rejilla, las marcas, el corte actual en cian y los vecinos en sus colores, y
    /// traduce el ratón a operaciones de <see cref="ProfileEditModel"/> (arrastrar un vértice, insertar, eliminar uno, un rango o los de una ventana, dibujar y
    /// fusionar polilíneas, medir). Toda la lógica de edición está en el modelo; el dibujo y el imán usan <see cref="ProfileView"/> y <see cref="ProfileSnap"/>.
    /// </summary>
    public class ProfileCanvas : Control
    {
        public ProfileEditModel Model { get; set; }
        public ProfileEditorSettings Settings { get; set; } = new ProfileEditorSettings();
        public ProfileView View { get; } = new ProfileView(100, 100);
        public string Title { get; set; } = "";
        public bool ShowGrid { get; set; } = true;
        public bool ShowMarks { get; set; } = true;
        public bool SnapVertices { get; set; } = true;
        public bool SnapMidpoints { get; set; } = true;
        public int BackCuts { get; set; }
        public int NextCuts { get; set; }

        ProfileTool _tool = ProfileTool.Select;
        public ProfileTool Tool { get { return _tool; } set { _tool = value; CancelPending(); Invalidate(); } }

        /// <summary>Texto de estado (coordenadas del cursor o resultado de una medida).</summary>
        public event Action<string> StatusChanged;
        /// <summary>Se hizo (o se intentó) una operación del modelo.</summary>
        public event Action<ProfileEditResult> Edited;
        /// <summary>Se terminó de dibujar una polilínea con la herramienta Dibujar, Fusionar o Fusión rápida.</summary>
        public event Action<List<TraPoint>, ProfileTool> PolylineFinished;

        // Estado del ratón
        enum Drag { None, Vertex, Rubber, Pan }
        Drag _drag = Drag.None;
        int _dragIndex = -1;
        PointF _downPx, _nowPx;
        double _dragX, _dragZ;
        double _panX0, _panZ0;
        int _rangeStart = -1;
        readonly List<TraPoint> _pending = new List<TraPoint>();
        bool _fit; // la vista sigue el ajuste a los vértices hasta que el usuario hace zoom o desplaza
        bool _haveMeasureA, _haveMeasureB;
        double _ax, _az, _bx, _bz;
        string _measureText = "";
        SnapResult _snap = new SnapResult();
        PointF _mouse; bool _inside;

        public ProfileCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            BackColor = Color.Black;
            Cursor = Cursors.Cross;
        }

        float Mark { get { return (float)Math.Max(0.2, Math.Min(5, Settings == null ? 1 : Settings.MarkScale)); } }
        double Tol { get { return 9 * Mark; } }

        void Status(string s) { var h = StatusChanged; if (h != null) h(s); }

        void Report(ProfileEditResult r)
        {
            var h = Edited; if (h != null) h(r);
            Invalidate();
        }

        public void CancelPending()
        {
            _drag = Drag.None; _dragIndex = -1; _rangeStart = -1; _pending.Clear(); _haveMeasureA = _haveMeasureB = false; _measureText = "";
        }

        // ------------------------------------------------------------------ Zoom

        public void ZoomExtents()
        {
            _fit = true;
            var c = Model == null ? null : Model.Current;
            if (c != null) View.ZoomExtents(c.Points, 0.1);
            Invalidate();
        }

        public void ZoomIn() { _fit = false; View.Zoom(1.25); Invalidate(); }
        public void ZoomOut() { _fit = false; View.Zoom(0.8); Invalidate(); }

        // ------------------------------------------------------------------ Dibujo

        static float Cl(double v) { return (float)Math.Max(-1e5, Math.Min(1e5, v)); }

        PointF Px(double offset, double elevation)
        {
            double x, y; View.ToScreen(offset, elevation, out x, out y);
            return new PointF(Cl(x), Cl(y));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            View.Resize(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
            Render(e.Graphics);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            View.Resize(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
            // Si la vista sigue el ajuste a los vértices (todavía sin zoom ni desplazamiento del usuario), se reajusta al nuevo tamaño
            if (_fit && Model != null && Model.Current != null) View.ZoomExtents(Model.Current.Points, 0.1);
            Invalidate();
        }

        /// <summary>Dibuja todo el visor en un <see cref="Graphics"/> (el de la ventana o el de una imagen, para las sondas).</summary>
        public void Render(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Black);
            double x0, x1, z0, z1; View.Bounds(out x0, out x1, out z0, out z1);
            double stepX = View.GridStep(true), stepZ = View.GridStep(false);
            using (var font = new Font("Segoe UI", 8f))
            using (var txt = new SolidBrush(Color.FromArgb(150, 150, 150)))
            using (var gridPen = new Pen(Color.FromArgb(38, 38, 38), 1f))
            using (var tick = new Pen(Color.FromArgb(120, 120, 120), 1f))
            {
                if (ShowGrid)
                {
                    foreach (double x in ProfileView.GridLines(x0, x1, stepX)) { var a = Px(x, z0); var b = Px(x, z1); g.DrawLine(gridPen, a, b); }
                    foreach (double z in ProfileView.GridLines(z0, z1, stepZ)) { var a = Px(x0, z); var b = Px(x1, z); g.DrawLine(gridPen, a, b); }
                }
                if (ShowGrid || ShowMarks)
                {
                    foreach (double x in ProfileView.GridLines(x0, x1, stepX))
                    {
                        var p = Px(x, z0);
                        if (ShowMarks) g.DrawLine(tick, p.X, View.Height - 1, p.X, View.Height - 7);
                        if (ShowGrid) g.DrawString(x.ToString("0.###", CultureInfo.InvariantCulture), font, txt, p.X + 2, View.Height - 20);
                    }
                    foreach (double z in ProfileView.GridLines(z0, z1, stepZ))
                    {
                        var p = Px(x0, z);
                        if (ShowMarks) g.DrawLine(tick, 0, p.Y, 6, p.Y);
                        if (ShowGrid) g.DrawString(z.ToString("0.###", CultureInfo.InvariantCulture), font, txt, 8, p.Y - 14);
                    }
                }
                // Eje (distancia 0)
                using (var axis = new Pen(Color.FromArgb(150, 150, 150), 1f) { DashStyle = DashStyle.Dash })
                {
                    var a = Px(0, z0); var b = Px(0, z1); g.DrawLine(axis, a, b);
                }
            }
            if (Model == null || Model.Current == null) return;
            var cur = Model.Current;

            // Cortes vecinos
            if (Settings == null || !Settings.SingleDrawing)
                foreach (var n in ProfileView.Neighbors(Model.ProfileCount, Model.ProfileIndex, BackCuts, NextCuts))
                {
                    var pts = Model.Document.Profiles[n.Index].Points;
                    if (pts.Count < 2) continue;
                    using (var pen = new Pen(Color.FromArgb(n.Color.R, n.Color.G, n.Color.B), 1f)) g.DrawLines(pen, pts.Select(t => Px(t.Offset, t.Elevation)).ToArray());
                }

            // Corte actual (con el vértice arrastrado en su sitio provisional)
            var drawPts = cur.Points.Select(t => new PointF[] { Px(t.Offset, t.Elevation) }).Select(a => a[0]).ToArray();
            if (_drag == Drag.Vertex && _dragIndex >= 0 && _dragIndex < drawPts.Length) drawPts[_dragIndex] = Px(_dragX, _dragZ);
            if (drawPts.Length >= 2)
                using (var pen = new Pen(Color.FromArgb(ProfileView.CurrentColor.R, ProfileView.CurrentColor.G, ProfileView.CurrentColor.B), 1.6f)) g.DrawLines(pen, drawPts);

            // Vértices
            float s = 2.5f * Mark;
            using (var hot = new SolidBrush(Settings == null ? Color.Cyan : Settings.HotPoint))
            using (var sel = new SolidBrush(Settings == null ? Color.Yellow : Settings.Selection))
            {
                var selected = new HashSet<int>(Model.Selection);
                for (int i = 0; i < drawPts.Length; i++)
                {
                    bool isSel = selected.Contains(i);
                    if (!ShowMarks && !isSel) continue;
                    float r = isSel ? s * 1.6f : s;
                    g.FillRectangle(isSel ? sel : hot, drawPts[i].X - r, drawPts[i].Y - r, 2 * r, 2 * r);
                }
            }

            using (var f = new Font("Segoe UI", 10f, FontStyle.Bold))
            {
                if (!string.IsNullOrEmpty(Title))
                    using (var b = new SolidBrush(Color.FromArgb(ProfileView.CurrentColor.R, ProfileView.CurrentColor.G, ProfileView.CurrentColor.B))) g.DrawString(Title, f, b, 10, 8);
                string pk = "PK : " + cur.Pk.ToString("0.000", CultureInfo.InvariantCulture);
                var sz = g.MeasureString(pk, f);
                g.DrawString(pk, f, Brushes.White, View.Width - sz.Width - 10, 8);
            }

            RenderOverlay(g, cur);
        }

        void RenderOverlay(Graphics g, TraProfile cur)
        {
            Color selC = Settings == null ? Color.Yellow : Settings.Selection;
            // Polilínea en curso
            if (_pending.Count > 0)
                using (var pen = new Pen(Color.White, 1.2f) { DashStyle = DashStyle.Dash })
                {
                    var pts = _pending.Select(t => Px(t.Offset, t.Elevation)).ToList();
                    if (pts.Count >= 2) g.DrawLines(pen, pts.ToArray());
                    if (_inside) { double mx, mz; Anchor(_mouse, out mx, out mz); g.DrawLine(pen, pts[pts.Count - 1], Px(mx, mz)); }
                    foreach (var p in pts) g.FillEllipse(Brushes.White, p.X - 3, p.Y - 3, 6, 6);
                }
            // Ventana de selección
            if (_drag == Drag.Rubber)
                using (var pen = new Pen(selC, 1f) { DashStyle = DashStyle.Dash })
                    g.DrawRectangle(pen, Math.Min(_downPx.X, _nowPx.X), Math.Min(_downPx.Y, _nowPx.Y), Math.Abs(_downPx.X - _nowPx.X), Math.Abs(_downPx.Y - _nowPx.Y));
            // Inicio de un rango
            if (_rangeStart >= 0 && _rangeStart < cur.Points.Count)
                using (var pen = new Pen(selC, 1.5f))
                {
                    var p = Px(cur.Points[_rangeStart].Offset, cur.Points[_rangeStart].Elevation);
                    g.DrawEllipse(pen, p.X - 7, p.Y - 7, 14, 14);
                }
            // Medida
            if (_haveMeasureA)
                using (var pen = new Pen(Color.White, 1.2f))
                using (var f = new Font("Segoe UI", 9f))
                {
                    var a = Px(_ax, _az);
                    PointF b;
                    if (_haveMeasureB) b = Px(_bx, _bz); else if (_inside) { double mx, mz; Anchor(_mouse, out mx, out mz); b = Px(mx, mz); } else b = a;
                    g.DrawLine(pen, a, b);
                    if (_measureText.Length > 0) g.DrawString(_measureText, f, Brushes.White, (a.X + b.X) / 2 + 6, (a.Y + b.Y) / 2 - 16);
                }
            // Imán y cursor
            if (_inside)
            {
                if (_snap.Kind != SnapKind.None)
                    using (var pen = new Pen(Settings == null ? Color.Lime : Settings.Snap, 1.6f))
                    {
                        var p = Px(_snap.Offset, _snap.Elevation); float r = 6 * Mark;
                        if (_snap.Kind == SnapKind.Vertex) g.DrawRectangle(pen, p.X - r, p.Y - r, 2 * r, 2 * r);
                        else g.DrawPolygon(pen, new[] { new PointF(p.X, p.Y - r), new PointF(p.X + r, p.Y + r), new PointF(p.X - r, p.Y + r) });
                    }
                using (var pen = new Pen(Settings == null ? Color.Lime : Settings.Cursor, 1f))
                {
                    float r = 9 * Mark;
                    g.DrawLine(pen, _mouse.X - r, _mouse.Y, _mouse.X + r, _mouse.Y);
                    g.DrawLine(pen, _mouse.X, _mouse.Y - r, _mouse.X, _mouse.Y + r);
                }
            }
        }

        // ------------------------------------------------------------------ Ratón

        /// <summary>Punto del perfil (con imán si procede) bajo una posición de pantalla.</summary>
        void Anchor(PointF px, out double x, out double z)
        {
            View.FromScreen(px.X, px.Y, out x, out z);
            if (_snap.Kind != SnapKind.None) { x = _snap.Offset; z = _snap.Elevation; }
        }

        void UpdateSnap(PointF px)
        {
            _snap = new SnapResult();
            if (Model == null || Model.Current == null) return;
            if (!SnapVertices && !SnapMidpoints) return;
            _snap = ProfileSnap.Find(View, Model.Current.Points, px.X, px.Y, Tol * 1.2, SnapVertices, SnapMidpoints);
        }

        int HitVertex(PointF px)
        {
            if (Model == null || Model.Current == null) return -1;
            var r = ProfileSnap.Find(View, Model.Current.Points, px.X, px.Y, Tol, true, false);
            return r.Kind == SnapKind.Vertex ? r.Index : -1;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _inside = true; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _inside = false; Invalidate(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            _fit = false;
            View.ZoomAt(e.X, e.Y, e.Delta > 0 ? 1.25 : 0.8);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (Model == null || Model.Current == null) return;
            var px = new PointF(e.X, e.Y);
            _downPx = _nowPx = px;
            if (e.Button == MouseButtons.Middle) { _fit = false; _drag = Drag.Pan; _panX0 = View.CenterX; _panZ0 = View.CenterZ; return; }
            if (e.Button == MouseButtons.Right)
            {
                if (_pending.Count > 0) FinishPolyline(); else CancelPending();
                Invalidate(); return;
            }
            if (e.Button != MouseButtons.Left) return;
            UpdateSnap(px);
            double wx, wz; Anchor(px, out wx, out wz);
            switch (_tool)
            {
                case ProfileTool.Select:
                    {
                        int hit = HitVertex(px);
                        var ctrl = (ModifierKeys & Keys.Control) != 0;
                        if (hit >= 0)
                        {
                            var sel = new List<int>(Model.Selection);
                            if (ctrl) { if (sel.Contains(hit)) sel.Remove(hit); else sel.Add(hit); Model.Select(sel); }
                            else if (!sel.Contains(hit)) Model.Select(new[] { hit });
                            _drag = Drag.Vertex; _dragIndex = hit; _dragX = Model.Current.Points[hit].Offset; _dragZ = Model.Current.Points[hit].Elevation;
                        }
                        else
                        {
                            if (!ctrl) Model.Select(new int[0]);
                            _drag = Drag.Rubber;
                        }
                        break;
                    }
                case ProfileTool.Insert: InsertAt(px); break;
                case ProfileTool.DeleteVertex:
                    {
                        int hit = HitVertex(px);
                        if (hit < 0) Status("Pinche sobre un vértice.");
                        else Report(Model.DeleteVertex(hit));
                        break;
                    }
                case ProfileTool.DeleteRange:
                    {
                        int hit = HitVertex(px);
                        if (hit < 0) { Status("Pinche sobre un vértice."); break; }
                        if (_rangeStart < 0) { _rangeStart = hit; Status("Pinche el último vértice del rango."); }
                        else { int a = _rangeStart; _rangeStart = -1; Report(Model.DeleteRange(a, hit)); }
                        break;
                    }
                case ProfileTool.DeleteWindow:
                case ProfileTool.ZoomWindow: _drag = Drag.Rubber; break;
                case ProfileTool.Draw:
                case ProfileTool.Merge:
                case ProfileTool.FastMerge:
                    _pending.Add(new TraPoint { Offset = wx, Elevation = wz, Layer = RefProgram.Code });
                    Status(_pending.Count + " puntos: clic derecho o Intro para terminar, Esc para cancelar.");
                    break;
                case ProfileTool.Measure:
                case ProfileTool.MeasureXY:
                    if (!_haveMeasureA || _haveMeasureB) { _ax = wx; _az = wz; _haveMeasureA = true; _haveMeasureB = false; _measureText = ""; Status("Pinche el segundo punto."); }
                    else
                    {
                        _bx = wx; _bz = wz; _haveMeasureB = true;
                        _measureText = ProfileMeasure.Between(_ax, _az, _bx, _bz).Text(_tool == ProfileTool.MeasureXY);
                        Status(_measureText);
                    }
                    break;
            }
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _mouse = new PointF(e.X, e.Y); _nowPx = _mouse; _inside = true;
            if (_drag == Drag.Pan)
            {
                View.CenterX = _panX0 - (e.X - _downPx.X) / View.Scale;
                View.CenterZ = _panZ0 + (e.Y - _downPx.Y) / (View.Scale * View.VerticalFactor);
                Invalidate(); return;
            }
            if (_drag == Drag.Vertex)
            {
                View.FromScreen(e.X, e.Y, out _dragX, out _dragZ);
                Invalidate(); return;
            }
            UpdateSnap(_mouse);
            double x, z; View.FromScreen(e.X, e.Y, out x, out z);
            if (_measureText.Length == 0 || !_haveMeasureB)
                Status("Desplazamiento: " + x.ToString("0.000", CultureInfo.InvariantCulture) + " · Cota: " + z.ToString("0.000", CultureInfo.InvariantCulture));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            var drag = _drag; _drag = Drag.None;
            if (Model == null || Model.Current == null) { Invalidate(); return; }
            if (e.Button != MouseButtons.Left) { Invalidate(); return; }
            double moved = Math.Sqrt((e.X - _downPx.X) * (e.X - _downPx.X) + (e.Y - _downPx.Y) * (e.Y - _downPx.Y));
            if (drag == Drag.Vertex)
            {
                int i = _dragIndex; _dragIndex = -1;
                if (moved > 3 && i >= 0 && i < Model.Current.Points.Count) Report(Model.MoveVertex(i, _dragX, _dragZ));
            }
            else if (drag == Drag.Rubber)
            {
                double xa, za, xb, zb;
                View.FromScreen(_downPx.X, _downPx.Y, out xa, out za); View.FromScreen(e.X, e.Y, out xb, out zb);
                if (moved > 4)
                {
                    double x0 = Math.Min(xa, xb), x1 = Math.Max(xa, xb), z0 = Math.Min(za, zb), z1 = Math.Max(za, zb);
                    if (_tool == ProfileTool.Select)
                    {
                        var inside = new List<int>(Model.Selection.Count == 0 ? new int[0] : (IEnumerable<int>)Model.Selection);
                        var pts = Model.Current.Points;
                        for (int i = 0; i < pts.Count; i++) if (pts[i].Offset >= x0 && pts[i].Offset <= x1 && pts[i].Elevation >= z0 && pts[i].Elevation <= z1 && !inside.Contains(i)) inside.Add(i);
                        Model.Select(inside);
                    }
                    else if (_tool == ProfileTool.DeleteWindow) Report(Model.DeleteInWindow(x0, x1, z0, z1));
                    else if (_tool == ProfileTool.ZoomWindow) { _fit = false; View.ZoomWindow(x0, z0, x1, z1); _tool = ProfileTool.Select; }
                }
            }
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && _pending.Count >= 2 && (_tool == ProfileTool.Draw || _tool == ProfileTool.Merge || _tool == ProfileTool.FastMerge))
            {
                _pending.RemoveAt(_pending.Count - 1); // el segundo clic del doble ya añadió el último punto repetido
                FinishPolyline();
            }
        }

        protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Return || keyData == Keys.Escape || keyData == Keys.Delete || base.IsInputKey(keyData); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { CancelPending(); Status("Cancelado."); Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Return && _pending.Count > 0) { FinishPolyline(); e.Handled = true; }
            else if (e.KeyCode == Keys.Delete && Model != null && Model.Selection.Count > 0) { Report(Model.DeleteSelected()); e.Handled = true; }
        }

        void FinishPolyline()
        {
            var pts = _pending.ToList(); _pending.Clear();
            int need = _tool == ProfileTool.Draw ? 2 : 1;
            if (pts.Count < need) { Status("La polilínea necesita al menos " + need + " puntos."); Invalidate(); return; }
            var h = PolylineFinished; if (h != null) h(pts, _tool);
            Invalidate();
        }

        /// <summary>Inserta un vértice donde se pincha sobre la línea del corte (con el imán de puntos medios si está activo).</summary>
        void InsertAt(PointF px)
        {
            var pts = Model.Current.Points;
            double bestD = Tol; double bx = 0, bz = 0; bool found = false;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                double ax, ay, cx, cy; View.ToScreen(pts[i].Offset, pts[i].Elevation, out ax, out ay); View.ToScreen(pts[i + 1].Offset, pts[i + 1].Elevation, out cx, out cy);
                double dx = cx - ax, dy = cy - ay, len2 = dx * dx + dy * dy;
                if (len2 < 1e-9) continue;
                double t = ((px.X - ax) * dx + (px.Y - ay) * dy) / len2;
                if (t <= 0 || t >= 1) continue;
                double qx = ax + t * dx, qy = ay + t * dy, d = Math.Sqrt((px.X - qx) * (px.X - qx) + (px.Y - qy) * (px.Y - qy));
                if (d < bestD) { bestD = d; found = true; View.FromScreen(qx, qy, out bx, out bz); }
            }
            if (!found) { Status("Pinche sobre la línea del perfil."); return; }
            if (_snap.Kind == SnapKind.Midpoint) { bx = _snap.Offset; bz = _snap.Elevation; }
            Report(Model.InsertVertex(bx, bz));
        }
    }
}
