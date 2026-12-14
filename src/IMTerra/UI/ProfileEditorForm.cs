using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Ventana «Editor de transversales» de IM-Terra (spec 037b, RF-13 a RF-16; equivalente del Cross Sections Editor de el programa de referencia, <c>Funciones_probadas.md</c> §48.3):
    /// lista de P.K., barra de navegación, tabla de vértices editable (Distancia, Cota, Código) con «+» y una papelera por vértice, visor con rejilla, marcas, factor
    /// vertical, zoom y cortes previsualizados, y edición con el ratón. Es una ventana modal; la lógica de edición es la de <see cref="ProfileEditModel"/>.
    /// </summary>
    public class ProfileEditorForm : Form
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        ProfileEditModel _model;
        string _path;
        readonly ProfileCanvas _canvas = new ProfileCanvas();
        readonly DataGridView _grid = new DataGridView();
        readonly ListBox _pks = new ListBox();
        readonly TrackBar _track = new TrackBar();
        readonly TextBox _pkBox = new TextBox();
        readonly Label _footer = new Label(), _title = new Label(), _statusLeft = new Label(), _statusRight = new Label();
        readonly ToolStripButton _grid1 = new ToolStripButton("Rejilla") { CheckOnClick = true, Checked = true, ToolTipText = "Mostrar u ocultar la rejilla" };
        readonly ToolStripButton _marks = new ToolStripButton("Marcas") { CheckOnClick = true, Checked = true, ToolTipText = "Mostrar u ocultar las marcas lineales y los vértices" };
        readonly NumericUpDown _back = new NumericUpDown { Minimum = 0, Maximum = 3, Width = 38 }, _next = new NumericUpDown { Minimum = 0, Maximum = 3, Width = 38 };
        readonly ToolStripComboBox _vfactor = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 60, ToolTipText = "Factor vertical" };
        readonly Dictionary<ProfileTool, ToolStripButton> _toolButtons = new Dictionary<ProfileTool, ToolStripButton>();
        ToolStripButton _undoBtn, _redoBtn;
        bool _loading;

        public bool Modified { get { return _model != null && _model.Modified; } }

        public ProfileEditorForm(string path)
        {
            Text = "Editor de transversales";
            Width = 1180; Height = 760; MinimumSize = new Size(880, 520);
            StartPosition = FormStartPosition.CenterParent;
            ShowIcon = false; KeyPreview = true;
            Font = new Font("Segoe UI", 9f);
            BackColor = Color.FromArgb(32, 32, 32); ForeColor = Color.Gainsboro;

            BuildLayout();
            ApplySettings();
            if (!string.IsNullOrWhiteSpace(path)) LoadFile(path);
            // La tabla selecciona la primera fila al mostrarse: se quita para que no haya un vértice seleccionado sin que el usuario lo pida
            Shown += (s, e) => { _grid.ClearSelection(); if (_model != null) _model.Select(new int[0]); _canvas.ZoomExtents(); };
        }

        // ------------------------------------------------------------------ Construcción

        ToolStrip NewStrip()
        {
            var t = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, RenderMode = ToolStripRenderMode.System, Dock = DockStyle.Top, BackColor = Color.FromArgb(48, 48, 48), ForeColor = Color.White };
            return t;
        }

        ToolStripButton Btn(string text, string tip, EventHandler click)
        {
            var b = new ToolStripButton(text) { ToolTipText = tip, ForeColor = Color.White };
            if (click != null) b.Click += click;
            return b;
        }

        ToolStripButton ToolBtn(ProfileTool tool, string text, string tip)
        {
            var b = new ToolStripButton(text) { ToolTipText = tip, CheckOnClick = false, ForeColor = Color.White };
            b.Click += (s, e) => SetTool(tool);
            _toolButtons[tool] = b;
            return b;
        }

        void BuildLayout()
        {
            // Barra 1: archivo, vista y ajustes
            var top = NewStrip();
            top.Items.Add(Btn("Abrir…", "Abrir un .TRA", (s, e) => OpenFile()));
            top.Items.Add(Btn("Guardar", "Guardar (con copia .BAK)", (s, e) => SaveFile(false)));
            top.Items.Add(Btn("Guardar como…", "Guardar con otro nombre", (s, e) => SaveFile(true)));
            top.Items.Add(new ToolStripSeparator());
            _grid1.CheckedChanged += (s, e) => { _canvas.ShowGrid = _grid1.Checked; _canvas.Invalidate(); };
            _marks.CheckedChanged += (s, e) => { _canvas.ShowMarks = _marks.Checked; _canvas.Invalidate(); };
            top.Items.Add(_grid1); top.Items.Add(_marks);
            top.Items.Add(new ToolStripSeparator());
            top.Items.Add(new ToolStripLabel("Anteriores") { ForeColor = Color.White });
            top.Items.Add(new ToolStripControlHost(_back));
            top.Items.Add(new ToolStripLabel("Posteriores") { ForeColor = Color.White });
            top.Items.Add(new ToolStripControlHost(_next));
            _back.ValueChanged += (s, e) => { if (_loading) return; _canvas.BackCuts = (int)_back.Value; Settings.PreviousCuts = (int)_back.Value; _canvas.Invalidate(); };
            _next.ValueChanged += (s, e) => { if (_loading) return; _canvas.NextCuts = (int)_next.Value; Settings.NextCuts = (int)_next.Value; _canvas.Invalidate(); };
            top.Items.Add(new ToolStripSeparator());
            top.Items.Add(new ToolStripLabel("Factor vertical") { ForeColor = Color.White });
            foreach (string f in new[] { "1:1", "2:1", "5:1", "10:1", "20:1" }) _vfactor.Items.Add(f);
            _vfactor.SelectedIndex = 0;
            _vfactor.SelectedIndexChanged += (s, e) =>
            {
                double[] v = { 1, 2, 5, 10, 20 };
                _canvas.View.VerticalFactor = v[Math.Max(0, _vfactor.SelectedIndex)];
                _canvas.ZoomExtents();
            };
            top.Items.Add(_vfactor);
            top.Items.Add(new ToolStripSeparator());
            top.Items.Add(Btn("Ajustes…", "Ajustes del editor", (s, e) => EditSettings()));

            // Barra 2: edición, herramientas y zoom
            var tools = NewStrip();
            _undoBtn = Btn("Deshacer", "Deshacer (Ctrl+Z)", (s, e) => Undo());
            _redoBtn = Btn("Rehacer", "Rehacer (Ctrl+Y)", (s, e) => Redo());
            tools.Items.Add(_undoBtn); tools.Items.Add(_redoBtn);
            tools.Items.Add(new ToolStripSeparator());
            tools.Items.Add(ToolBtn(ProfileTool.Select, "Seleccionar", "Seleccionar y arrastrar vértices; arrastre en vacío para seleccionar con una ventana; Supr elimina lo seleccionado"));
            tools.Items.Add(ToolBtn(ProfileTool.Insert, "Insertar", "Insertar un vértice pinchando sobre la línea"));
            tools.Items.Add(ToolBtn(ProfileTool.DeleteVertex, "Eliminar", "Eliminar el vértice pinchado"));
            tools.Items.Add(ToolBtn(ProfileTool.DeleteRange, "Rango", "Eliminar los vértices entre dos vértices pinchados"));
            tools.Items.Add(ToolBtn(ProfileTool.DeleteWindow, "Ventana", "Eliminar los vértices dentro de una ventana"));
            tools.Items.Add(ToolBtn(ProfileTool.Draw, "Dibujar", "Dibujar una polilínea y guardarla como el corte de un P.K."));
            tools.Items.Add(ToolBtn(ProfileTool.Merge, "Fusionar", "Fusionar una polilínea: sustituye los vértices de su rango"));
            tools.Items.Add(ToolBtn(ProfileTool.FastMerge, "Fusión rápida", "Fusión rápida: añade los puntos sin quitar nada"));
            tools.Items.Add(ToolBtn(ProfileTool.Measure, "Medir", "Medir distancia y pendiente entre dos puntos"));
            tools.Items.Add(ToolBtn(ProfileTool.MeasureXY, "Medir (XY)", "Medir las diferencias de distancia y de cota entre dos puntos"));
            tools.Items.Add(new ToolStripSeparator());
            tools.Items.Add(Btn("Zoom +", "Zoom más", (s, e) => _canvas.ZoomIn()));
            tools.Items.Add(Btn("Zoom −", "Zoom menos", (s, e) => _canvas.ZoomOut()));
            tools.Items.Add(ToolBtn(ProfileTool.ZoomWindow, "Zoom ventana", "Zoom a una ventana"));
            tools.Items.Add(Btn("Extensión", "Zoom extensión", (s, e) => _canvas.ZoomExtents()));
            tools.Items.Add(new ToolStripSeparator());
            var snapV = new ToolStripButton("Imán vértices") { CheckOnClick = true, Checked = true, ToolTipText = "Referencia a los vértices", ForeColor = Color.White };
            var snapM = new ToolStripButton("Imán medios") { CheckOnClick = true, Checked = true, ToolTipText = "Referencia a los puntos medios de las aristas", ForeColor = Color.White };
            snapV.CheckedChanged += (s, e) => _canvas.SnapVertices = snapV.Checked;
            snapM.CheckedChanged += (s, e) => _canvas.SnapMidpoints = snapM.Checked;
            tools.Items.Add(snapV); tools.Items.Add(snapM);

            // Panel de vértices (izquierda)
            _grid.AllowUserToAddRows = false; _grid.AllowUserToDeleteRows = false; _grid.AllowUserToResizeRows = false; _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; _grid.MultiSelect = true; _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Color.FromArgb(40, 40, 40); _grid.GridColor = Color.FromArgb(70, 70, 70); _grid.BorderStyle = BorderStyle.None;
            _grid.EnableHeadersVisualStyles = false;
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(48, 48, 48); _grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            _grid.DefaultCellStyle.BackColor = Color.FromArgb(40, 40, 40); _grid.DefaultCellStyle.ForeColor = Color.White; _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(200, 90, 0);
            _grid.Columns.Add("off", "Distancia"); _grid.Columns.Add("z", "Cota"); _grid.Columns.Add("code", "Código");
            _grid.Columns[0].Width = 80; _grid.Columns[1].Width = 80; _grid.Columns[2].Width = 70;
            var del = new DataGridViewButtonColumn { Name = "del", HeaderText = "", Text = "×", UseColumnTextForButtonValue = true, Width = 28 };
            _grid.Columns.Add(del);
            _grid.CellEndEdit += GridCellEndEdit;
            _grid.CellClick += (s, e) => { if (e.ColumnIndex == 3 && e.RowIndex >= 0 && !_loading) Report(_model.DeleteVertex(e.RowIndex)); };
            _grid.SelectionChanged += (s, e) =>
            {
                if (_loading || _model == null) return;
                _model.Select(_grid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index));
                _canvas.Invalidate();
            };
            _title.Dock = DockStyle.Top; _title.Height = 26; _title.Font = new Font("Segoe UI", 9f, FontStyle.Bold); _title.ForeColor = Color.White; _title.Padding = new Padding(6, 6, 0, 0);
            var add = new Button { Text = "+ Añadir vértice…", Dock = DockStyle.Top, Height = 28, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(70, 70, 70) };
            add.Click += (s, e) => AddVertex();
            var delPk = new Button { Text = "Eliminar PK", Dock = DockStyle.Right, Width = 110, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(150, 50, 30) };
            delPk.Click += (s, e) => DeletePk();
            _footer.Dock = DockStyle.Fill; _footer.ForeColor = Color.Gainsboro; _footer.Padding = new Padding(6, 4, 0, 0);
            var foot = new Panel { Dock = DockStyle.Bottom, Height = 54 };
            foot.Controls.Add(_footer); foot.Controls.Add(delPk);
            var left = new Panel { Dock = DockStyle.Left, Width = 300 };
            left.Controls.Add(_grid); left.Controls.Add(add); left.Controls.Add(_title); left.Controls.Add(foot);

            // Lista de PK (derecha)
            _pks.Dock = DockStyle.Fill; _pks.BackColor = Color.FromArgb(40, 40, 40); _pks.ForeColor = Color.White; _pks.BorderStyle = BorderStyle.None;
            _pks.SelectedIndexChanged += (s, e) => { if (!_loading && _pks.SelectedIndex >= 0 && _model != null && _model.GoToIndex(_pks.SelectedIndex)) Reload(true); };
            var right = new Panel { Dock = DockStyle.Right, Width = 100 };
            right.Controls.Add(_pks); right.Controls.Add(new Label { Text = "PK", Dock = DockStyle.Top, Height = 24, ForeColor = Color.White, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Padding = new Padding(4, 4, 0, 0) });

            // Navegación (abajo)
            var nav = new Panel { Dock = DockStyle.Bottom, Height = 42, BackColor = Color.FromArgb(40, 40, 40) };
            Button NavBtn(string t, int x, EventHandler h) { var b = new Button { Text = t, Left = x, Top = 8, Width = 34, Height = 26, FlatStyle = FlatStyle.Flat, ForeColor = Color.White }; b.Click += h; return b; }
            nav.Controls.Add(NavBtn("|<", 8, (s, e) => Go(() => _model.First())));
            nav.Controls.Add(NavBtn("<", 46, (s, e) => Go(() => _model.Previous())));
            _pkBox.Left = 86; _pkBox.Top = 11; _pkBox.Width = 80; _pkBox.TextAlign = HorizontalAlignment.Right;
            _pkBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Return) return;
                double pk;
                if (double.TryParse(_pkBox.Text.Replace(',', '.'), NumberStyles.Float, Inv, out pk) && _model.GoToPk(pk)) Reload(true); else SetMessage("No hay corte en ese P.K.");
                e.Handled = e.SuppressKeyPress = true;
            };
            nav.Controls.Add(_pkBox);
            nav.Controls.Add(NavBtn(">", 172, (s, e) => Go(() => _model.Next())));
            nav.Controls.Add(NavBtn(">|", 210, (s, e) => Go(() => _model.Last())));
            _track.Left = 256; _track.Top = 6; _track.Height = 30; _track.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top; _track.TickStyle = TickStyle.None; _track.AutoSize = false;
            _track.Width = 700;
            _track.Scroll += (s, e) => { if (!_loading && _model != null && _model.GoToIndex(_track.Value)) Reload(true); };
            nav.Controls.Add(_track);
            nav.Resize += (s, e) => _track.Width = Math.Max(100, nav.Width - 276);

            // Estado
            var status = new Panel { Dock = DockStyle.Bottom, Height = 22, BackColor = Color.FromArgb(200, 90, 0) };
            _statusLeft.Dock = DockStyle.Left; _statusLeft.Width = 360; _statusLeft.ForeColor = Color.White; _statusLeft.Padding = new Padding(8, 3, 0, 0); _statusLeft.Text = "Desplazamiento: · Cota:";
            _statusRight.Dock = DockStyle.Fill; _statusRight.ForeColor = Color.White; _statusRight.Padding = new Padding(8, 3, 0, 0);
            status.Controls.Add(_statusRight); status.Controls.Add(_statusLeft);

            _canvas.Dock = DockStyle.Fill;
            _canvas.StatusChanged += s => { if (s.StartsWith("Desplazamiento", StringComparison.Ordinal)) _statusLeft.Text = s; else SetMessage(s); };
            _canvas.Edited += r => AfterEdit(r);
            _canvas.PolylineFinished += (pts, tool) => PolylineDone(pts, tool);

            Controls.Add(_canvas); Controls.Add(left); Controls.Add(right); Controls.Add(nav); Controls.Add(status); Controls.Add(tools); Controls.Add(top);
            SetTool(ProfileTool.Select);
        }

        ProfileEditorSettings Settings { get { return AppSettings.Current.RevisorPerfiles ?? (AppSettings.Current.RevisorPerfiles = new ProfileEditorSettings()); } }

        void ApplySettings()
        {
            var s = Settings;
            _canvas.Settings = s;
            _loading = true;
            _back.Value = Math.Max(0, Math.Min(3, s.PreviousCuts)); _next.Value = Math.Max(0, Math.Min(3, s.NextCuts));
            _loading = false;
            _canvas.BackCuts = (int)_back.Value; _canvas.NextCuts = (int)_next.Value;
            _canvas.Invalidate();
        }

        void EditSettings()
        {
            var s = Settings;
            if (OptionsForm.Edit("Ajustes del editor de transversales", ref s, "Zoom automático, cortes previsualizados, colores del cursor, los puntos calientes, el imán y la selección, y escala de las marcas."))
            {
                AppSettings.Current.RevisorPerfiles = s;
                AppSettings.Save();
                ApplySettings();
            }
        }

        // ------------------------------------------------------------------ Estado y recarga

        void SetTool(ProfileTool tool)
        {
            _canvas.Tool = tool;
            foreach (var kv in _toolButtons) kv.Value.Checked = kv.Key == tool && tool != ProfileTool.ZoomWindow;
            if (tool == ProfileTool.ZoomWindow) _toolButtons[tool].Checked = true;
            SetMessage(ToolHint(tool));
            _canvas.Focus();
        }

        static string ToolHint(ProfileTool t)
        {
            switch (t)
            {
                case ProfileTool.Select: return "Seleccione o arrastre vértices.";
                case ProfileTool.Insert: return "Pinche sobre la línea del perfil para insertar un vértice.";
                case ProfileTool.DeleteVertex: return "Pinche el vértice que quiere eliminar.";
                case ProfileTool.DeleteRange: return "Pinche el primer vértice del rango.";
                case ProfileTool.DeleteWindow: return "Arrastre una ventana: se eliminan los vértices que contiene.";
                case ProfileTool.Draw: return "Pinche los puntos de la polilínea; clic derecho o Intro para terminar.";
                case ProfileTool.Merge: return "Pinche los puntos de la polilínea; sustituye los vértices de su rango.";
                case ProfileTool.FastMerge: return "Pinche los puntos; se añaden sin quitar vértices.";
                case ProfileTool.Measure: return "Pinche el primer punto.";
                case ProfileTool.MeasureXY: return "Pinche el primer punto.";
                case ProfileTool.ZoomWindow: return "Arrastre la ventana a la que hacer zoom.";
            }
            return "";
        }

        void SetMessage(string s) { _statusRight.Text = s ?? ""; }

        void Go(Func<bool> move) { if (_model != null && move()) Reload(true); }

        void Report(ProfileEditResult r) { AfterEdit(r); }

        void AfterEdit(ProfileEditResult r)
        {
            if (r != null) SetMessage(r.Ok ? (r.Message.Length > 0 ? r.Message : "") : "** " + r.Message);
            Reload(false);
        }

        /// <summary>Vuelve a rellenar todo desde el modelo; con <paramref name="navigated"/> (cambio de P.K.) aplica el zoom automático.</summary>
        void Reload(bool navigated)
        {
            if (_model == null) return;
            _loading = true;
            try
            {
                var c = _model.Current;
                _title.Text = (string.IsNullOrEmpty(_path) ? "(sin nombre)" : Path.GetFileNameWithoutExtension(_path));
                _canvas.Title = _title.Text;
                _grid.Rows.Clear();
                if (c != null)
                    foreach (var p in c.Points) _grid.Rows.Add(p.Offset.ToString("0.000", Inv), p.Elevation.ToString("0.000", Inv), p.Layer ?? "");
                _grid.ClearSelection();
                foreach (int i in _model.Selection) if (i < _grid.Rows.Count) _grid.Rows[i].Selected = true;
                if (_pks.Items.Count != _model.ProfileCount || navigated == false)
                {
                    _pks.BeginUpdate(); _pks.Items.Clear();
                    foreach (double pk in _model.Pks) _pks.Items.Add(pk.ToString("0.000", Inv));
                    _pks.EndUpdate();
                }
                if (_model.ProfileIndex < _pks.Items.Count) _pks.SelectedIndex = _model.ProfileIndex;
                _track.Minimum = 0; _track.Maximum = Math.Max(0, _model.ProfileCount - 1); _track.Value = Math.Max(0, Math.Min(_track.Maximum, _model.ProfileIndex));
                _pkBox.Text = c == null ? "" : c.Pk.ToString("0.000", Inv);
                double zt = double.NaN;
                if (c != null) { var ax = c.Points.FirstOrDefault(t => Math.Abs(t.Offset) < CrossGenerate.AxisTolerance); if (ax != null) zt = ax.Elevation; }
                _footer.Text = "Elementos : " + (c == null ? 0 : c.Points.Count) + "     PK: " + (c == null ? "" : c.Pk.ToString("0.000", Inv)) + "\r\nZt = " + (double.IsNaN(zt) ? "—" : zt.ToString("0.000", Inv));
                _undoBtn.Enabled = _model.CanUndo; _redoBtn.Enabled = _model.CanRedo;
                Text = "Editor de transversales" + (Modified ? " *" : "");
            }
            finally { _loading = false; }
            if (navigated && Settings.AutoZoom) _canvas.ZoomExtents();
            _canvas.Invalidate();
        }

        // ------------------------------------------------------------------ Tabla de vértices

        static bool ParseNum(object v, out double d)
        {
            d = 0; if (v == null) return false;
            return double.TryParse(Convert.ToString(v, Inv).Trim().Replace(',', '.'), NumberStyles.Float, Inv, out d);
        }

        void GridCellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (_loading || _model == null || _model.Current == null || e.RowIndex < 0 || e.RowIndex >= _model.Current.Points.Count) return;
            var pt = _model.Current.Points[e.RowIndex];
            object val = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
            ProfileEditResult r;
            if (e.ColumnIndex == 2) r = _model.SetCode(e.RowIndex, Convert.ToString(val, Inv));
            else
            {
                double d;
                if (!ParseNum(val, out d)) { SetMessage("** Valor numérico no válido."); Reload(false); return; }
                r = e.ColumnIndex == 0 ? _model.MoveVertex(e.RowIndex, d, pt.Elevation) : _model.MoveVertex(e.RowIndex, pt.Offset, d);
            }
            AfterEdit(r);
        }

        void AddVertex()
        {
            if (_model == null || _model.Current == null) return;
            var last = _model.Current.Points.LastOrDefault();
            var v = SmallInputForm.Ask("Añadir vértice", new[] { "Distancia", "Cota", "Código" }, new[] { last == null ? "0" : (last.Offset + 1).ToString("0.###", Inv), last == null ? "0" : last.Elevation.ToString("0.###", Inv), "" });
            if (v == null) return;
            double d, z;
            if (!ParseNum(v[0], out d) || !ParseNum(v[1], out z)) { SetMessage("** Distancia y cota deben ser números."); return; }
            AfterEdit(_model.InsertVertex(d, z, string.IsNullOrWhiteSpace(v[2]) ? null : v[2].Trim()));
        }

        void DeletePk()
        {
            if (_model == null || _model.Current == null) return;
            if (MessageBox.Show(this, "Se eliminará el corte completo del P.K. " + _model.Pk.ToString("0.000", Inv) + ". ¿Continuar?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            AfterEdit(_model.DeleteProfile());
            Reload(true);
        }

        void PolylineDone(List<TraPoint> pts, ProfileTool tool)
        {
            if (_model == null) return;
            if (tool == ProfileTool.Draw)
            {
                var v = SmallInputForm.Ask("Dibujar un corte", new[] { "P.K. del corte" }, new[] { _model.Pk.ToString("0.000", Inv) });
                if (v == null) return;
                double pk;
                if (!ParseNum(v[0], out pk)) { SetMessage("** P.K. no válido."); return; }
                var r = _model.ReplaceProfile(pk, pts);
                AfterEdit(r);
                if (r.Ok) Reload(true);
            }
            else AfterEdit(_model.MergePoints(pts, tool == ProfileTool.Merge));
        }

        void Undo() { if (_model != null && _model.CanUndo) { _model.Undo(); Reload(false); } }
        void Redo() { if (_model != null && _model.CanRedo) { _model.Redo(); Reload(false); } }

        // ------------------------------------------------------------------ Archivos

        /// <summary>Carga un .TRA en el editor.</summary>
        public void LoadFile(string path)
        {
            var doc = TraFile.Read(Path.GetFullPath(path));
            if (doc.Profiles.Count == 0) throw new InvalidOperationException("El fichero no tiene perfiles.");
            _model = new ProfileEditModel(doc);
            _path = Path.GetFullPath(path);
            _canvas.Model = _model;
            Reload(true);
            _canvas.ZoomExtents();
        }

        bool ConfirmDiscard()
        {
            if (!Modified) return true;
            var r = MessageBox.Show(this, "Hay cambios sin guardar. ¿Guardarlos?", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) return SaveFile(false);
            return true;
        }

        void OpenFile()
        {
            if (!ConfirmDiscard()) return;
            using (var dlg = new OpenFileDialog { Filter = "Perfiles transversales de REF (*.tra)|*.tra|Todos los ficheros|*.*", Title = "Abrir transversales" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { LoadFile(dlg.FileName); } catch (Exception ex) { SetMessage("** " + ex.Message); }
            }
        }

        /// <summary>Guarda con el formato estándar y una copia .BAK; devuelve false si se cancela o falla.</summary>
        bool SaveFile(bool saveAs)
        {
            if (_model == null) return false;
            string path = _path;
            if (saveAs || string.IsNullOrEmpty(path))
                using (var dlg = new SaveFileDialog { Filter = "Perfiles transversales de REF (*.tra)|*.tra", Title = "Guardar los transversales", DefaultExt = "tra", OverwritePrompt = true, FileName = string.IsNullOrEmpty(path) ? "" : Path.GetFileName(path) })
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                    path = dlg.FileName;
                }
            try
            {
                string bak = _model.Save(path, true);
                _path = path;
                SetMessage("Guardado en " + path + (bak != null ? " (copia " + Path.GetFileName(bak) + ")" : "") + ".");
                Reload(false);
                return true;
            }
            catch (Exception ex) { SetMessage("** " + ex.Message); return false; }
        }

        // ------------------------------------------------------------------ Teclado y cierre

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Z)) { Undo(); return true; }
            if (keyData == (Keys.Control | Keys.Y)) { Redo(); return true; }
            if (keyData == (Keys.Control | Keys.S)) { SaveFile(false); return true; }
            if (ActiveControl == _canvas && _model != null)
            {
                if (keyData == Keys.Left || keyData == Keys.PageUp) { Go(() => _model.Previous()); return true; }
                if (keyData == Keys.Right || keyData == Keys.PageDown) { Go(() => _model.Next()); return true; }
                if (keyData == Keys.Home) { Go(() => _model.First()); return true; }
                if (keyData == Keys.End) { Go(() => _model.Last()); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult != DialogResult.None && e.CloseReason == CloseReason.UserClosing && !ConfirmDiscard()) { e.Cancel = true; DialogResult = DialogResult.None; return; }
            if (!e.Cancel) { try { AppSettings.Save(); } catch { } }
            base.OnFormClosing(e);
        }

        /// <summary>Abre la ventana modal sobre un .TRA.</summary>
        public static void Run(string path)
        {
            using (var f = new ProfileEditorForm(path))
                Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(null, f, false);
        }
    }

    /// <summary>Cuadro pequeño con varios campos de texto (aceptar/anular) para pedir un vértice o un P.K.</summary>
    public class SmallInputForm : Form
    {
        readonly TextBox[] _boxes;

        SmallInputForm(string title, string[] labels, string[] defaults)
        {
            Text = title; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false; Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(300, 20 + labels.Length * 30 + 48);
            _boxes = new TextBox[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                Controls.Add(new Label { Text = labels[i], Left = 12, Top = 18 + i * 30, Width = 110, AutoSize = false });
                _boxes[i] = new TextBox { Left = 130, Top = 14 + i * 30, Width = 150, Text = defaults != null && i < defaults.Length ? defaults[i] : "" };
                Controls.Add(_boxes[i]);
            }
            var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Left = 118, Top = 20 + labels.Length * 30, Width = 80 };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Left = 204, Top = 20 + labels.Length * 30, Width = 80 };
            Controls.Add(ok); Controls.Add(cancel); AcceptButton = ok; CancelButton = cancel;
        }

        /// <summary>Muestra el cuadro y devuelve los textos de los campos, o null si se anula.</summary>
        public static string[] Ask(string title, string[] labels, string[] defaults)
        {
            using (var f = new SmallInputForm(title, labels, defaults))
            {
                if (f.ShowDialog() != DialogResult.OK) return null;
                return f._boxes.Select(b => b.Text).ToArray();
            }
        }
    }
}
