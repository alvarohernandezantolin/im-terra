using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Ventana «Entrada de puntos» (spec 053, RF-10; Funciones_probadas §69): tabla con nombre, nivel, X, Y, Z y código; una fila de entrada con
    /// una casilla por campo (desmarcada = el valor queda fijo; el nombre, desmarcado, se numera solo); Intro pasa al campo siguiente y en el
    /// último añade la fila (o sustituye la que se editaba con doble clic); Borrar, Nivel… y Código…; vista previa en planta; los repetidos se
    /// marcan en rojo sin impedir aceptar (D-5). La lógica es la de <see cref="PointEntryTable"/>.
    /// </summary>
    public class PointEntryForm : Form
    {
        readonly PointEntryTable _table;
        readonly List<EditPoint> _existing;
        readonly ListView _list = new ListView();
        readonly TextBox[] _box = new TextBox[6];
        readonly CheckBox[] _use = new CheckBox[6];
        readonly Label _msg = new Label { AutoSize = false, Height = 20, Dock = DockStyle.Bottom, ForeColor = Color.Firebrick, Padding = new Padding(8, 2, 8, 0) };
        readonly Panel _preview = new Panel { Dock = DockStyle.Right, Width = 260, BackColor = Color.FromArgb(33, 40, 48) };
        int _editing = -1;
        static readonly string[] Titles = { "Nombre", "Nivel", "Coord. X", "Coord. Y", "Coord. Z", "Código" };
        const int IName = 0, ILevel = 1, IX = 2, IY = 3, IZ = 4, ICode = 5;

        public PointEntryForm(PointEntryTable table, IList<EditPoint> existing)
        {
            _table = table ?? new PointEntryTable(null);
            _existing = existing == null ? new List<EditPoint>() : existing.ToList();
            Text = "Entrada de puntos";
            Width = 900; Height = 520;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);

            _list.View = View.Details; _list.FullRowSelect = true; _list.GridLines = true; _list.HideSelection = false; _list.MultiSelect = false;
            _list.Dock = DockStyle.Fill; _list.Font = new Font("Consolas", 9f);
            int[] widths = { 90, 60, 120, 120, 90, 130 };
            for (int i = 0; i < 6; i++) _list.Columns.Add(Titles[i], widths[i], i >= IX && i <= IZ ? HorizontalAlignment.Right : HorizontalAlignment.Left);
            _list.DoubleClick += (s, e) => EditSelected();

            var fields = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 96, ColumnCount = 6, RowCount = 3, Padding = new Padding(8, 6, 8, 2) };
            float[] pct = { 14, 10, 20, 20, 14, 22 };
            for (int i = 0; i < 6; i++)
            {
                fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, pct[i]));
                _use[i] = new CheckBox { Text = Titles[i], Checked = true, AutoSize = true };
                _box[i] = new TextBox { Dock = DockStyle.Fill };
                int k = i;
                _use[i].CheckedChanged += (s, e) => FieldState(k);
                _box[i].KeyDown += FieldKey;
                fields.Controls.Add(_use[i], i, 0);
                fields.Controls.Add(_box[i], i, 1);
            }
            var del = new Button { Text = "Borrar", Dock = DockStyle.Fill };
            del.Click += (s, e) => DeleteSelected();
            var lev = new Button { Text = "Nivel...", Dock = DockStyle.Fill };
            lev.Click += (s, e) => PickFrom(lev, Enumerable.Range(0, Levels.Names.Length).Select(i => i + " - " + Levels.Names[i]), v => _box[ILevel].Text = v.Split(' ')[0]);
            var cod = new Button { Text = "Código...", Dock = DockStyle.Fill };
            cod.Click += (s, e) => PickFrom(cod, Codes(), v => _box[ICode].Text = v);
            fields.Controls.Add(del, 0, 2); fields.SetColumnSpan(del, 2);
            fields.Controls.Add(lev, 2, 2); fields.SetColumnSpan(lev, 2);
            fields.Controls.Add(cod, 4, 2); fields.SetColumnSpan(cod, 2);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Width = 90 };
            buttons.Controls.Add(cancel); buttons.Controls.Add(ok);
            AcceptButton = null; // Intro pasa de campo y añade; Aceptar solo con el botón
            CancelButton = cancel;

            _preview.Paint += (s, e) => DrawPreview(e.Graphics, _preview.ClientRectangle);

            var left = new Panel { Dock = DockStyle.Fill };
            left.Controls.Add(_list);
            left.Controls.Add(fields);
            Controls.Add(left);
            Controls.Add(_preview);
            Controls.Add(_msg);
            Controls.Add(buttons);

            _box[ILevel].Text = "0";
            _box[ICode].Text = "Insertado";
            _box[IName].Text = _table.NextName();
            FormClosing += OnClosing;
            Fill(-1);
            Shown += (s, e) => { FocusFirst(); };
        }

        /// <summary>Para la sonda: el cuadro pintado en un mapa de bits. Se muestra fuera de la pantalla (sin mostrarlo, los controles no se
        /// pintan) y se oculta después, sin pasar por la pregunta de cierre.</summary>
        public Bitmap Snapshot()
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-4000, -4000);
            ShowInTaskbar = false;
            Show();
            Application.DoEvents();
            var bmp = new Bitmap(Width, Height);
            DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
            Hide();
            return bmp;
        }

        /// <summary>Para la sonda: filas que muestra la tabla.</summary>
        internal int RowCount { get { return _list.Items.Count; } }

        IEnumerable<string> Codes()
        {
            return _existing.Select(p => p.Code).Concat(_table.Rows.Select(r => r.Code)).Concat(new[] { "Insertado" })
                .Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c, StringComparer.OrdinalIgnoreCase).Take(200);
        }

        void PickFrom(Control anchor, IEnumerable<string> items, Action<string> set)
        {
            var m = new ContextMenuStrip();
            foreach (string it in items) { string v = it; m.Items.Add(v, null, (s, e) => set(v)); }
            if (m.Items.Count == 0) m.Items.Add("(ninguno)").Enabled = false;
            m.Show(anchor, new Point(0, anchor.Height));
        }

        void FieldState(int i)
        {
            if (i == IName)
            {
                _box[IName].Enabled = _use[IName].Checked;
                if (!_use[IName].Checked) _box[IName].Text = _table.NextName();
            }
            else _box[i].ReadOnly = !_use[i].Checked;
        }

        /// <summary>Campos que se rellenan fila a fila (los activos), en orden.</summary>
        List<int> Active()
        {
            var l = new List<int>();
            for (int i = 0; i < 6; i++) if (_use[i].Checked) l.Add(i);
            return l;
        }

        void FocusFirst()
        {
            var a = Active();
            int i = a.Count > 0 ? a[0] : IX;
            _box[i].Focus(); _box[i].SelectAll();
        }

        void FieldKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            int cur = Array.IndexOf(_box, sender as TextBox);
            var a = Active();
            int pos = a.IndexOf(cur);
            if (pos >= 0 && pos < a.Count - 1) { _box[a[pos + 1]].Focus(); _box[a[pos + 1]].SelectAll(); return; }
            AddRow();
        }

        void AddRow()
        {
            _msg.Text = "";
            string name = _use[IName].Checked ? _box[IName].Text : _table.NextName();
            string err;
            bool ok = _editing >= 0
                ? _table.Replace(_editing, name, _box[ILevel].Text, _box[IX].Text, _box[IY].Text, _box[IZ].Text, _box[ICode].Text, out err)
                : _table.Add(name, _box[ILevel].Text, _box[IX].Text, _box[IY].Text, _box[IZ].Text, _box[ICode].Text, out err);
            if (!ok) { _msg.Text = err; return; }
            int row = _editing >= 0 ? _editing : _table.Rows.Count - 1;
            _editing = -1;
            Fill(row);
            var last = _table.Rows[row];
            if (last.RepeatedName || last.RepeatedXY) _msg.Text = (last.RepeatedName ? "Nombre repetido. " : "") + (last.RepeatedXY ? "Hay otro punto en esas coordenadas X Y." : "");
            // Como el programa de referencia: el nombre sube en 1, X Y Z se vacían y nivel y código se mantienen (los campos fijos no cambian)
            _box[IName].Text = _table.NextName();
            foreach (int i in new[] { IX, IY, IZ }) if (_use[i].Checked) _box[i].Clear();
            FocusFirst();
        }

        void EditSelected()
        {
            if (_list.SelectedIndices.Count == 0) return;
            int i = _list.SelectedIndices[0];
            var r = _table.Rows[i];
            _editing = i;
            _use[IName].Checked = true;
            _box[IName].Text = r.Name;
            _box[ILevel].Text = r.Level.ToString(CultureInfo.InvariantCulture);
            _box[IX].Text = r.X.ToString("0.###", CultureInfo.InvariantCulture);
            _box[IY].Text = r.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _box[IZ].Text = double.IsNaN(r.Z) ? "" : r.Z.ToString("0.###", CultureInfo.InvariantCulture);
            _box[ICode].Text = r.Code;
            _msg.Text = "Editando la fila " + (i + 1) + ": Intro en el último campo la sustituye.";
            FocusFirst();
        }

        void DeleteSelected()
        {
            if (_list.SelectedIndices.Count == 0) { _msg.Text = "Seleccione una fila para borrar."; return; }
            int i = _list.SelectedIndices[0];
            _table.RemoveAt(i);
            _editing = -1;
            if (!_use[IName].Checked || _box[IName].Text.Length == 0) _box[IName].Text = _table.NextName();
            Fill(Math.Min(i, _table.Rows.Count - 1));
        }

        void Fill(int select)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var r in _table.Rows)
            {
                var it = new ListViewItem(r.Name);
                it.SubItems.Add(r.Level.ToString(CultureInfo.InvariantCulture));
                it.SubItems.Add(r.X.ToString("0.000", CultureInfo.InvariantCulture));
                it.SubItems.Add(r.Y.ToString("0.000", CultureInfo.InvariantCulture));
                it.SubItems.Add(double.IsNaN(r.Z) ? "" : r.Z.ToString("0.000", CultureInfo.InvariantCulture));
                it.SubItems.Add(r.Code);
                if (r.RepeatedName || r.RepeatedXY) it.ForeColor = Color.Firebrick;
                _list.Items.Add(it);
            }
            if (select >= 0 && select < _list.Items.Count) { _list.Items[select].Selected = true; _list.Items[select].EnsureVisible(); }
            _list.EndUpdate();
            _preview.Invalidate();
        }

        void OnClosing(object sender, FormClosingEventArgs e)
        {
            if (DialogResult == DialogResult.OK || _table.Rows.Count == 0) return;
            if (MessageBox.Show(this, "Se perderán los puntos introducidos. ¿Continuar?", "Entrada de puntos", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                e.Cancel = true;
        }

        /// <summary>Vista previa en planta: las filas (cian, con su nombre) y los puntos del dibujo de alrededor (gris).</summary>
        void DrawPreview(Graphics g, Rectangle r)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(_preview.BackColor);
            using (var f = new Font("Segoe UI", 8f))
            using (var muted = new SolidBrush(Color.FromArgb(150, 165, 180)))
            {
                if (_table.Rows.Count == 0) { g.DrawString("Vista previa: los puntos de la tabla aparecerán aquí, con los del dibujo que los rodean.", f, muted, new RectangleF(10, 10, r.Width - 20, r.Height - 20)); return; }
                double x0 = _table.Rows.Min(p => p.X), x1 = _table.Rows.Max(p => p.X), y0 = _table.Rows.Min(p => p.Y), y1 = _table.Rows.Max(p => p.Y);
                double span = Math.Max(Math.Max(x1 - x0, y1 - y0), 10) * 1.3;
                double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
                double scale = (Math.Min(r.Width, r.Height) - 30) / span;
                Func<double, double, PointF> P = (x, y) => new PointF((float)(r.Width / 2 + (x - cx) * scale), (float)(r.Height / 2 - (y - cy) * scale));
                using (var grey = new SolidBrush(Color.FromArgb(110, 120, 130)))
                    foreach (var p in _existing)
                        if (Math.Abs(p.X - cx) < span / 2 && Math.Abs(p.Y - cy) < span / 2) { var c = P(p.X, p.Y); g.FillEllipse(grey, c.X - 2, c.Y - 2, 4, 4); }
                using (var cyan = new SolidBrush(Color.FromArgb(0, 200, 220)))
                using (var red = new SolidBrush(Color.FromArgb(235, 90, 80)))
                    foreach (var p in _table.Rows)
                    {
                        var c = P(p.X, p.Y);
                        var b = p.RepeatedName || p.RepeatedXY ? red : cyan;
                        g.FillEllipse(b, c.X - 3, c.Y - 3, 6, 6);
                        g.DrawString(p.Name, f, b, c.X + 4, c.Y - 14);
                    }
                g.DrawString(_table.Rows.Count + (_table.Rows.Count == 1 ? " punto" : " puntos") + " en la tabla; en rojo, los repetidos (se crean igual).", f, muted, new RectangleF(8, r.Height - 34, r.Width - 16, 32));
            }
        }
    }
}
