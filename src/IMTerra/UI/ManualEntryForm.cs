using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Ventana «Entrada de datos de perfiles transversales» (spec 034c, RF-7 y RF-8; Funciones_probadas §45.5): tabla con P.K., distancia, cota y
    /// código; cuatro campos; Intro añade el vértice (el P.K. se conserva y el foco pasa a la distancia); Modo inserción / sustituir la fila
    /// seleccionada; Pedir códigos; Borrar. La lógica es la de <see cref="CrossManual"/>; aquí solo se muestra y se escribe en el documento.
    /// </summary>
    public class ManualEntryForm : Form
    {
        readonly ListView _list = new ListView();
        readonly TextBox _pk = new TextBox(), _off = new TextBox(), _z = new TextBox(), _code = new TextBox();
        readonly CheckBox _insert = new CheckBox { Text = "Modo Inserción", Checked = true, AutoSize = true };
        readonly CheckBox _ask = new CheckBox { Text = "Pedir Códigos", AutoSize = true };
        readonly Label _msg = new Label { AutoSize = false, Height = 20, Dock = DockStyle.Bottom, ForeColor = Color.Firebrick };
        TraDocument _doc;

        /// <summary>El documento tal como queda al aceptar.</summary>
        public TraDocument Result { get { return _doc; } }

        public ManualEntryForm(TraDocument start, string title)
        {
            _doc = start ?? new TraDocument();
            Text = "Entrada de datos de perfiles transversales" + (string.IsNullOrEmpty(title) ? "" : " - " + title);
            Width = 560; Height = 520;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);

            _list.View = View.Details; _list.FullRowSelect = true; _list.GridLines = true; _list.HideSelection = false; _list.MultiSelect = false;
            _list.Dock = DockStyle.Fill; _list.Font = new Font("Consolas", 9f);
            foreach (string h in new[] { "P.K.", "Distancia", "Cota", "Código" }) _list.Columns.Add(h, h == "Código" ? 150 : 100, h == "Código" ? HorizontalAlignment.Left : HorizontalAlignment.Right);
            _list.SelectedIndexChanged += (s, e) => LoadSelection();

            var fields = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 108, ColumnCount = 4, RowCount = 3, Padding = new Padding(8, 6, 8, 2) };
            for (int i = 0; i < 4; i++) fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            fields.Controls.Add(new Label { Text = "P.K.", AutoSize = true }, 0, 0);
            fields.Controls.Add(new Label { Text = "Distancia", AutoSize = true }, 1, 0);
            fields.Controls.Add(new Label { Text = "Cota", AutoSize = true }, 2, 0);
            fields.Controls.Add(new Label { Text = "Código", AutoSize = true }, 3, 0);
            foreach (var t in new[] { _pk, _off, _z, _code }) { t.Dock = DockStyle.Fill; t.KeyDown += FieldKey; }
            fields.Controls.Add(_pk, 0, 1); fields.Controls.Add(_off, 1, 1); fields.Controls.Add(_z, 2, 1); fields.Controls.Add(_code, 3, 1);
            fields.Controls.Add(_insert, 0, 2); fields.Controls.Add(_ask, 1, 2);
            var del = new Button { Text = "Borrar", Width = 80 };
            del.Click += (s, e) => DeleteSelected();
            fields.Controls.Add(del, 3, 2);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Width = 90 };
            buttons.Controls.Add(cancel); buttons.Controls.Add(ok);
            AcceptButton = null; // Intro añade vértices; Aceptar solo con el botón
            CancelButton = cancel;

            Controls.Add(_list);
            Controls.Add(fields);
            Controls.Add(_msg);
            Controls.Add(buttons);
            Fill(-1);
            Shown += (s, e) => { _pk.Focus(); };
        }

        static bool Parse(string s, out double v)
        {
            return double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        /// <summary>Posición (PK, índice en el corte) de la fila seleccionada.</summary>
        bool Selected(out double pk, out int index)
        {
            pk = 0; index = -1;
            if (_list.SelectedIndices.Count == 0) return false;
            var rows = CrossManual.Rows(_doc);
            int r = _list.SelectedIndices[0];
            if (r >= rows.Count) return false;
            double p = rows[r].Pk;
            pk = p;
            index = rows.Take(r).Count(x => Math.Abs(x.Pk - p) < 1e-6);
            return true;
        }

        void Fill(int select)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var r in CrossManual.Rows(_doc))
            {
                var it = new ListViewItem(r.Pk.ToString("0.000", CultureInfo.InvariantCulture));
                it.SubItems.Add(r.Offset.ToString("0.000", CultureInfo.InvariantCulture));
                it.SubItems.Add(r.Elevation.ToString("0.000", CultureInfo.InvariantCulture));
                it.SubItems.Add(r.Code ?? "");
                _list.Items.Add(it);
            }
            if (select >= 0 && select < _list.Items.Count) { _list.Items[select].Selected = true; _list.Items[select].EnsureVisible(); }
            _list.EndUpdate();
        }

        void LoadSelection()
        {
            var rows = CrossManual.Rows(_doc);
            if (_list.SelectedIndices.Count == 0 || _list.SelectedIndices[0] >= rows.Count) return;
            var r = rows[_list.SelectedIndices[0]];
            _pk.Text = r.Pk.ToString("0.###", CultureInfo.InvariantCulture);
            _off.Text = r.Offset.ToString("0.###", CultureInfo.InvariantCulture);
            _z.Text = r.Elevation.ToString("0.###", CultureInfo.InvariantCulture);
            _code.Text = r.Code ?? "";
        }

        void FieldKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            if (sender == _pk) { _off.Focus(); return; }
            if (sender == _off) { _z.Focus(); return; }
            if (sender == _z && _ask.Checked) { _code.Focus(); return; }
            AddRow();
        }

        void AddRow()
        {
            _msg.Text = "";
            double pk, off, z;
            if (!Parse(_pk.Text, out pk) || !Parse(_off.Text, out off) || !Parse(_z.Text, out z)) { _msg.Text = "El P.K., la distancia y la cota deben ser números."; return; }
            try
            {
                double selPk; int selIdx;
                int index;
                if (!_insert.Checked && Selected(out selPk, out selIdx))
                {
                    _doc = CrossManual.ReplaceVertex(_doc, selPk, selIdx, off, z, _code.Text.Trim());
                    if (Math.Abs(selPk - pk) > 1e-6) { _msg.Text = "Sustituir mantiene el P.K. de la fila seleccionada."; pk = selPk; _pk.Text = pk.ToString("0.###", CultureInfo.InvariantCulture); }
                    index = selIdx;
                }
                else _doc = CrossManual.Insert(_doc, pk, off, z, _code.Text.Trim(), out index);
                var rows = CrossManual.Rows(_doc);
                int row = -1, n = -1;
                for (int i = 0; i < rows.Count; i++) if (Math.Abs(rows[i].Pk - pk) < 1e-6 && ++n == index) { row = i; break; }
                Fill(row);
            }
            catch (ArgumentException ex) { _msg.Text = ex.Message; return; }
            _off.Clear(); _z.Clear(); _code.Clear();
            _off.Focus();
        }

        void DeleteSelected()
        {
            double pk; int idx;
            if (!Selected(out pk, out idx)) { _msg.Text = "Seleccione una fila para borrar."; return; }
            int sel = _list.SelectedIndices[0];
            try { _doc = CrossManual.DeleteVertex(_doc, pk, idx); }
            catch (ArgumentException ex) { _msg.Text = ex.Message; return; }
            Fill(Math.Min(sel, _list.Items.Count - 1));
        }
    }
}
