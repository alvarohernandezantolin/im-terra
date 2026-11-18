using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Exportar puntos: campos (orden y selección), separador, decimales, cabecera y fichero.
    /// </summary>
    public class ExportPointsForm : Form
    {
        static readonly string[] SepNames = { "Espacios", "Tabulador", "Coma", "Punto y coma" };

        readonly TextBox _file = new TextBox { Dock = DockStyle.Fill };
        readonly CheckedListBox _fields = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = false };
        readonly ComboBox _sep = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        readonly CheckBox _comma = new CheckBox { Text = "Coma decimal", AutoSize = true };
        readonly NumericUpDown _decXY = new NumericUpDown { Minimum = 0, Maximum = 8, Width = 50 };
        readonly NumericUpDown _decZ = new NumericUpDown { Minimum = 0, Maximum = 8, Width = 50 };
        readonly CheckBox _header = new CheckBox { Text = "Línea de cabecera", AutoSize = true };
        readonly NumericUpDown _start = new NumericUpDown { Minimum = 0, Maximum = 100000000, Width = 90 };
        readonly CheckBox _all = new CheckBox { Text = "Incluir todas las entidades seleccionadas (no sólo puntos)", AutoSize = true };
        readonly CheckBox _textZ = new CheckBox { Text = "Textos: usar su valor como cota", AutoSize = true };
        readonly CheckBox _dups = new CheckBox { Text = "Eliminar puntos repetidos", AutoSize = true };
        readonly TextBox _preview = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9f) };
        readonly IList<PointRecord> _sample;

        public ExportOptions Options { get; }

        public ExportPointsForm(ExportOptions o, IList<PointRecord> sample, int count)
        {
            Options = o;
            _sample = sample;
            Text = "Exportar puntos (" + count + " entidades)";
            Width = 760;
            Height = 560;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            ShowIcon = false;
            Font = new Font("Segoe UI", 9f);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(8) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

            var fileRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
            fileRow.Controls.Add(new Label { Text = "Fichero:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            fileRow.Controls.Add(_file, 1, 0);
            var browse = new Button { Text = "...", Dock = DockStyle.Fill };
            browse.Click += (s, e) => Browse();
            fileRow.Controls.Add(browse, 2, 0);
            root.Controls.Add(fileRow, 0, 0);
            root.SetColumnSpan(fileRow, 2);

            // Campos
            var fieldsBox = new GroupBox { Text = "Campos (marque y ordene)", Dock = DockStyle.Fill };
            var fl = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2 };
            fl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            fl.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            fl.Controls.Add(_fields, 0, 0);
            var updown = new FlowLayoutPanel { Dock = DockStyle.Fill };
            var up = new Button { Text = "Subir", Width = 70 };
            var down = new Button { Text = "Bajar", Width = 70 };
            up.Click += (s, e) => MoveField(-1);
            down.Click += (s, e) => MoveField(1);
            updown.Controls.Add(up);
            updown.Controls.Add(down);
            fl.Controls.Add(updown, 0, 1);
            fieldsBox.Controls.Add(fl);
            root.Controls.Add(fieldsBox, 0, 1);

            // Opciones + vista previa
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2 };
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 180));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var opts = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            var r1 = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            r1.Controls.Add(new Label { Text = "Separador:", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            _sep.Items.AddRange(SepNames);
            r1.Controls.Add(_sep);
            _comma.Margin = new Padding(12, 5, 3, 0);
            r1.Controls.Add(_comma);
            _header.Margin = new Padding(12, 5, 3, 0);
            r1.Controls.Add(_header);
            opts.Controls.Add(r1);
            var r2 = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            r2.Controls.Add(new Label { Text = "Decimales XY:", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            r2.Controls.Add(_decXY);
            r2.Controls.Add(new Label { Text = "Decimales Z:", AutoSize = true, Margin = new Padding(12, 7, 3, 0) });
            r2.Controls.Add(_decZ);
            r2.Controls.Add(new Label { Text = "Numerar sin nombre desde:", AutoSize = true, Margin = new Padding(12, 7, 3, 0) });
            r2.Controls.Add(_start);
            opts.Controls.Add(r2);
            opts.Controls.Add(_all);
            opts.Controls.Add(_textZ);
            opts.Controls.Add(_dups);
            right.Controls.Add(opts, 0, 0);
            var pv = new GroupBox { Text = "Vista previa", Dock = DockStyle.Fill };
            pv.Controls.Add(_preview);
            right.Controls.Add(pv, 0, 1);
            root.Controls.Add(right, 1, 1);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Width = 90 };
            var ok = new Button { Text = "Exportar", Width = 90 };
            ok.Click += (s, e) => Accept();
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            root.Controls.Add(buttons, 0, 2);
            root.SetColumnSpan(buttons, 2);
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(root);

            // Valores
            var order = PointFormat.ParseFields(o.Fields);
            var allFields = new[] { PointField.Nombre, PointField.X, PointField.Y, PointField.Z, PointField.Codigo };
            foreach (var f in order) if (f != PointField.Ignorar) _fields.Items.Add(new FieldItem(f), true);
            foreach (var f in allFields) if (!order.Contains(f)) _fields.Items.Add(new FieldItem(f), false);
            _sep.SelectedIndex = (int)o.Separator;
            _comma.Checked = o.DecimalComma;
            _decXY.Value = Math.Max(0, Math.Min(8, o.DecimalsXY));
            _decZ.Value = Math.Max(0, Math.Min(8, o.DecimalsZ));
            _header.Checked = o.Header;
            _start.Value = Math.Max(0, o.StartNumber);
            _all.Checked = o.IncludeAllEntities;
            _textZ.Checked = o.TextAsZ;
            _dups.Checked = o.RemoveDuplicates;
            _file.Text = o.LastFile ?? "";

            EventHandler upd = (s, e) => UpdatePreview();
            _sep.SelectedIndexChanged += upd;
            _comma.CheckedChanged += upd;
            _decXY.ValueChanged += upd;
            _decZ.ValueChanged += upd;
            _header.CheckedChanged += upd;
            _fields.ItemCheck += (s, e) => BeginInvoke((Action)UpdatePreview);
            Shown += upd;
        }

        sealed class FieldItem
        {
            public readonly PointField F;
            public FieldItem(PointField f) { F = f; }
            public override string ToString() => F == PointField.Codigo ? "Código" : F.ToString();
        }

        void MoveField(int dir)
        {
            int i = _fields.SelectedIndex, j = i + dir;
            if (i < 0 || j < 0 || j >= _fields.Items.Count) return;
            var item = _fields.Items[i];
            bool chk = _fields.GetItemChecked(i);
            _fields.Items.RemoveAt(i);
            _fields.Items.Insert(j, item);
            _fields.SetItemChecked(j, chk);
            _fields.SelectedIndex = j;
            UpdatePreview();
        }

        void Browse()
        {
            using (var dlg = new SaveFileDialog { Filter = "Texto (*.txt)|*.txt|CSV (*.csv)|*.csv|Puntos MDT (*.pun)|*.pun|Todos (*.*)|*.*", Title = "Exportar puntos" })
            {
                if (!string.IsNullOrEmpty(_file.Text))
                {
                    try { dlg.InitialDirectory = Path.GetDirectoryName(_file.Text); dlg.FileName = Path.GetFileName(_file.Text); } catch { }
                }
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _file.Text = dlg.FileName;
                    if (dlg.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) && _sep.SelectedIndex == 0)
                        _sep.SelectedIndex = 3;
                }
            }
        }

        PointFormat CurrentFormat()
        {
            var fields = new List<PointField>();
            for (int i = 0; i < _fields.Items.Count; i++)
                if (_fields.GetItemChecked(i)) fields.Add(((FieldItem)_fields.Items[i]).F);
            return new PointFormat
            {
                Fields = fields,
                Separator = (FieldSeparator)Math.Max(0, _sep.SelectedIndex),
                DecimalComma = _comma.Checked,
                DecimalsXY = (int)_decXY.Value,
                DecimalsZ = (int)_decZ.Value,
                WriteHeader = _header.Checked
            };
        }

        void UpdatePreview()
        {
            try
            {
                var f = CurrentFormat();
                string tmp = Path.GetTempFileName();
                PointFile.Write(tmp, _sample.Take(15), f);
                _preview.Text = File.ReadAllText(tmp);
                File.Delete(tmp);
            }
            catch (Exception ex) { _preview.Text = ex.Message; }
        }

        void Accept()
        {
            var f = CurrentFormat();
            if (f.Fields.Count == 0) { MessageBox.Show(this, "Marque al menos un campo.", Text); return; }
            if (string.IsNullOrWhiteSpace(_file.Text)) { Browse(); if (string.IsNullOrWhiteSpace(_file.Text)) return; }
            Options.Fields = f.FieldsString;
            Options.Separator = f.Separator;
            Options.DecimalComma = f.DecimalComma;
            Options.DecimalsXY = f.DecimalsXY;
            Options.DecimalsZ = f.DecimalsZ;
            Options.Header = f.WriteHeader;
            Options.StartNumber = (int)_start.Value;
            Options.IncludeAllEntities = _all.Checked;
            Options.TextAsZ = _textZ.Checked;
            Options.RemoveDuplicates = _dups.Checked;
            Options.LastFile = _file.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
