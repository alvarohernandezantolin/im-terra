using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Ventana «Entrada de Datos de Perfiles Longitudinales» (spec 064a, RF-16; §84): tabla Distancia, Cota y Código; tres campos; Intro pasa de campo en
    /// campo y, en el código, añade el vértice en su sitio por distancia (o, sin <i>Modo Inserción</i>, modifica la fila elegida); <i>Borrar</i>. La lógica
    /// es la de <see cref="LonManual"/>; aquí solo se muestra.
    /// </summary>
    public class LonEntryForm : Form
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly ListView _list = new ListView();
        readonly TextBox _pk = new TextBox(), _z = new TextBox(), _code = new TextBox();
        readonly CheckBox _insert = new CheckBox { Text = "Modo Inserción", Checked = true, AutoSize = true };
        readonly Label _msg = new Label { AutoSize = false, Height = 20, Dock = DockStyle.Bottom, ForeColor = Color.Firebrick };
        readonly List<LonPoint> _pts;

        /// <summary>Los vértices tal como quedan al aceptar.</summary>
        public List<LonPoint> Result { get { return _pts; } }

        public LonEntryForm(IEnumerable<LonPoint> start, string title) : this(start, title, false) { }

        /// <param name="tools">Con <i>Desplazar P.K.</i>, <i>Desplazar Cotas</i> e <i>Invertir</i> (Revisar Perfil, spec 064b, RF-9).</param>
        public LonEntryForm(IEnumerable<LonPoint> start, string title, bool tools)
        {
            _pts = new List<LonPoint>();
            if (start != null) foreach (var p in start) _pts.Add(new LonPoint { Pk = p.Pk, Elevation = p.Elevation, Comment = p.Comment });
            Text = "Entrada de Datos de Perfiles Longitudinales" + (string.IsNullOrEmpty(title) ? "" : " - " + title);
            Width = 440; Height = 520;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);

            _list.View = View.Details; _list.FullRowSelect = true; _list.GridLines = true; _list.HideSelection = false; _list.MultiSelect = false;
            _list.Dock = DockStyle.Fill; _list.Font = new Font("Consolas", 9f);
            foreach (string h in new[] { "Distancia", "Cota", "Código" }) _list.Columns.Add(h, h == "Código" ? 170 : 100, h == "Código" ? HorizontalAlignment.Left : HorizontalAlignment.Right);
            _list.SelectedIndexChanged += (s, e) => LoadSelection();

            var fields = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 108, ColumnCount = 3, RowCount = 3, Padding = new Padding(8, 6, 8, 2) };
            for (int i = 0; i < 3; i++) fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            fields.Controls.Add(new Label { Text = "Distancia", AutoSize = true }, 0, 0);
            fields.Controls.Add(new Label { Text = "Cota", AutoSize = true }, 1, 0);
            fields.Controls.Add(new Label { Text = "Código", AutoSize = true }, 2, 0);
            foreach (var t in new[] { _pk, _z, _code }) { t.Dock = DockStyle.Fill; t.KeyDown += FieldKey; }
            fields.Controls.Add(_pk, 0, 1); fields.Controls.Add(_z, 1, 1); fields.Controls.Add(_code, 2, 1);
            fields.Controls.Add(_insert, 0, 2);
            var del = new Button { Text = "Borrar", Width = 80 };
            del.Click += (s, e) => DeleteSelected();
            fields.Controls.Add(del, 2, 2);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Width = 90 };
            buttons.Controls.Add(cancel); buttons.Controls.Add(ok);
            AcceptButton = null; // Intro añade vértices; Aceptar solo con el botón
            CancelButton = cancel;

            Controls.Add(_list);
            if (tools)
            {
                var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, Padding = new Padding(6, 4, 6, 0) };
                bar.Controls.Add(new Label { Text = "Valor", AutoSize = true, Margin = new Padding(0, 7, 4, 0) });
                bar.Controls.Add(_value);
                var bPk = new Button { Text = "Desplazar P.K.", AutoSize = true };
                var bZ = new Button { Text = "Desplazar Cotas", AutoSize = true };
                var bInv = new Button { Text = "Invertir", AutoSize = true };
                bPk.Click += (s, e) => Apply(0); bZ.Click += (s, e) => Apply(1); bInv.Click += (s, e) => Apply(2);
                bar.Controls.Add(bPk); bar.Controls.Add(bZ); bar.Controls.Add(bInv);
                Controls.Add(bar);
                Height += 36;
            }
            Controls.Add(fields);
            Controls.Add(_msg);
            Controls.Add(buttons);
            Fill(-1);
            Shown += (s, e) => { _pk.Focus(); };
        }

        readonly TextBox _value = new TextBox { Width = 80 };

        /// <summary>0: el primer PK pasa a ser «Valor»; 1: suma «Valor» a las cotas; 2: invierte el perfil (con <see cref="LonEdit"/>).</summary>
        void Apply(int op)
        {
            _msg.Text = "";
            if (_pts.Count == 0) { _msg.Text = "El perfil no tiene vértices."; return; }
            double v = 0;
            if (op != 2 && !Parse(_value.Text, out v)) { _msg.Text = "Escriba un número en «Valor»."; return; }
            var doc = new LonDocument();
            doc.Points.AddRange(_pts);
            var res = op == 0 ? LonEdit.ShiftPk(doc, v) : op == 1 ? LonEdit.ShiftElevation(doc, v) : LonEdit.Invert(doc);
            _pts.Clear();
            _pts.AddRange(res.Points);
            Fill(-1);
        }

        static bool Parse(string s, out double v)
        {
            return double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);
        }

        int SelectedRow { get { return _list.SelectedIndices.Count == 0 ? -1 : _list.SelectedIndices[0]; } }

        void Fill(int select)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var p in _pts)
            {
                var it = new ListViewItem(p.Pk.ToString("0.000", Inv));
                it.SubItems.Add(p.Elevation.ToString("0.000", Inv));
                it.SubItems.Add(p.Comment ?? "");
                _list.Items.Add(it);
            }
            if (select >= 0 && select < _list.Items.Count) { _list.Items[select].Selected = true; _list.Items[select].EnsureVisible(); }
            _list.EndUpdate();
        }

        void LoadSelection()
        {
            int r = SelectedRow;
            if (r < 0 || r >= _pts.Count) return;
            _pk.Text = _pts[r].Pk.ToString("0.000", Inv);
            _z.Text = _pts[r].Elevation.ToString("0.000", Inv);
            _code.Text = _pts[r].Comment ?? "";
        }

        void FieldKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            if (sender == _pk) { _z.Focus(); _z.SelectAll(); return; }
            if (sender == _z) { _code.Focus(); _code.SelectAll(); return; }
            AddRow();
        }

        void AddRow()
        {
            _msg.Text = "";
            double pk, z;
            if (!Parse(_pk.Text, out pk) || !Parse(_z.Text, out z)) { _msg.Text = "La distancia y la cota deben ser números."; return; }
            try
            {
                int sel = SelectedRow;
                int at = !_insert.Checked && sel >= 0 ? LonManual.Replace(_pts, sel, pk, z, _code.Text) : LonManual.Insert(_pts, pk, z, _code.Text);
                Fill(at);
            }
            catch (ArgumentException ex) { _msg.Text = ex.Message; return; }
            _pk.Focus(); _pk.SelectAll();
        }

        void DeleteSelected()
        {
            int sel = SelectedRow;
            if (sel < 0) { _msg.Text = "Seleccione una fila para borrar."; return; }
            try { LonManual.Remove(_pts, sel); }
            catch (ArgumentException ex) { _msg.Text = ex.Message; return; }
            Fill(Math.Min(sel, _pts.Count - 1));
        }
    }
}
