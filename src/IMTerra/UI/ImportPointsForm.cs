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
    /// Importar puntos: elección del fichero, asignación de cada columna (Nombre, X, Y, Z, Código o Ignorar),
    /// separador, coma decimal, líneas de cabecera y opciones de dibujo/visibilidad de atributos.
    /// </summary>
    public class ImportPointsForm : Form
    {
        static readonly string[] SepNames = { "Espacios", "Tabulador", "Coma", "Punto y coma" };
        static readonly string[] FieldNames = { "(Ignorar)", "Nombre", "X", "Y", "Z", "Código" };

        readonly TextBox _file = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        readonly ComboBox _sep = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
        readonly CheckBox _comma = new CheckBox { Text = "Coma decimal", AutoSize = true };
        readonly NumericUpDown _skip = new NumericUpDown { Minimum = 0, Maximum = 1000, Width = 55 };
        readonly FlowLayoutPanel _cols = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false, Height = 54 };
        readonly DataGridView _grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, BackgroundColor = SystemColors.Window
        };
        readonly Label _status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray };
        readonly SettingsPanel _props = new SettingsPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        readonly Panel _preview = new PreviewBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 6) };
        readonly List<ComboBox> _fieldCombos = new List<ComboBox>();

        string[] _lines = new string[0];
        bool _loading;

        public string FilePath => _file.Text.Trim();
        public PointFormat Format { get; private set; } = new PointFormat();
        public PointDrawOptions DrawOptions { get; }

        readonly CheckBox _byCodes = new CheckBox { Text = "Dibujar por códigos", AutoSize = true, Margin = new Padding(3, 8, 3, 0) };

        /// <summary>Casilla «Dibujar por códigos» (spec 010): tras importar, dibuja líneas y bloques con la BDC y las opciones de ITPUNCOD.</summary>
        public bool DrawByCodes { get => _byCodes.Checked; set => _byCodes.Checked = value; }

        public ImportPointsForm(ImportFormatOptions last, PointDrawOptions draw, bool drawByCodes = false)
        {
            DrawOptions = draw;
            _byCodes.Checked = drawByCodes;
            Text = "Importar puntos";
            Width = 1080;
            Height = 640;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            ShowIcon = false;
            Font = new Font("Segoe UI", 9f);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(8) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));

            // --- Izquierda
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

            var fileRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
            fileRow.Controls.Add(new Label { Text = "Fichero:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            _file.Dock = DockStyle.Fill;
            fileRow.Controls.Add(_file, 1, 0);
            var browse = new Button { Text = "...", Dock = DockStyle.Fill };
            browse.Click += (s, e) => Browse();
            fileRow.Controls.Add(browse, 2, 0);
            left.Controls.Add(fileRow, 0, 0);

            var fmtRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            fmtRow.Controls.Add(new Label { Text = "Separador:", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            _sep.Items.AddRange(SepNames);
            fmtRow.Controls.Add(_sep);
            _comma.Margin = new Padding(12, 5, 3, 0);
            fmtRow.Controls.Add(_comma);
            fmtRow.Controls.Add(new Label { Text = "Saltar líneas:", AutoSize = true, Margin = new Padding(12, 7, 3, 0) });
            fmtRow.Controls.Add(_skip);
            var detect = new Button { Text = "Detectar formato", AutoSize = true, Margin = new Padding(12, 2, 3, 0) };
            detect.Click += (s, e) => Detect();
            fmtRow.Controls.Add(detect);
            left.Controls.Add(fmtRow, 0, 1);

            left.Controls.Add(new Label { Text = "Asigne el campo de cada columna:", AutoSize = true }, 0, 2);
            left.Controls.Add(_cols, 0, 3);
            left.Controls.Add(_grid, 0, 4);
            left.Controls.Add(_status, 0, 5);

            // --- Derecha
            // Opciones de dibujo con vista previa de cómo quedarán los puntos
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3 };
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 260)); // dibujo + ficha de parámetros
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            Previews.Reset();
            var drawPreview = Previews.For(typeof(PointDrawOptions));
            _preview.Paint += (s, e) => drawPreview(e.Graphics, _preview.ClientRectangle, DrawOptions);
            _props.Bind(DrawOptions);
            _props.ValueChanged += (s, e) => _preview.Invalidate();
            right.Controls.Add(_preview, 0, 0);
            right.Controls.Add(_props, 0, 1);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Width = 90 };
            var ok = new Button { Text = "Importar", Width = 90 };
            ok.Click += (s, e) => Accept();
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            buttons.Controls.Add(_byCodes);
            new ToolTip().SetToolTip(_byCodes, "Tras importar, dibuja líneas, cierres, arcos y bloques con los códigos de los puntos (BDC de el programa de referencia y opciones de ITPUNCOD).");
            right.Controls.Add(buttons, 0, 2);
            AcceptButton = ok;
            CancelButton = cancel;

            root.Controls.Add(left, 0, 0);
            root.Controls.Add(right, 1, 0);
            Controls.Add(root);

            // Valores previos
            _loading = true;
            _sep.SelectedIndex = (int)last.Separator;
            _comma.Checked = last.DecimalComma;
            _skip.Value = Math.Min(1000, Math.Max(0, last.SkipLines));
            Format.Fields = PointFormat.ParseFields(last.Fields);
            _loading = false;

            _sep.SelectedIndexChanged += (s, e) => FormatChanged();
            _comma.CheckedChanged += (s, e) => FormatChanged();
            _skip.ValueChanged += (s, e) => FormatChanged();

            // Ruta escrita a mano: se carga al pulsar Intro o al salir del campo
            _file.PreviewKeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) e.IsInputKey = true; };
            _file.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                if (File.Exists(FilePath)) LoadFile(FilePath, true);
            };
            _file.Leave += (s, e) =>
            {
                if (File.Exists(FilePath) && !string.Equals(FilePath, _loadedPath, StringComparison.OrdinalIgnoreCase)) LoadFile(FilePath, true);
            };

            if (!string.IsNullOrEmpty(last.LastFile) && File.Exists(last.LastFile)) LoadFile(last.LastFile, false);
        }

        string _loadedPath;

        /// <summary>Panel con doble búfer para la vista previa.</summary>
        sealed class PreviewBox : Panel
        {
            public PreviewBox()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                BackColor = Previews.Background;
            }
        }

        void Browse()
        {
            using (var dlg = new OpenFileDialog { Filter = PointFile.Filter, Title = "Fichero de puntos" })
            {
                if (File.Exists(FilePath)) dlg.InitialDirectory = Path.GetDirectoryName(FilePath);
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadFile(dlg.FileName, true);
            }
        }

        void LoadFile(string path, bool detect)
        {
            try
            {
                _file.Text = path;
                _loadedPath = path;
                _lines = PointFile.ReadLines(path, 200);
                if (detect) Detect(); else FormatChanged();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "No se puede leer el fichero:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void Detect()
        {
            if (_lines.Length == 0) return;
            var g = PointFile.Guess(_lines);
            _loading = true;
            _sep.SelectedIndex = (int)g.Separator;
            _comma.Checked = g.DecimalComma;
            _skip.Value = g.SkipLines;
            Format.Fields = g.Fields;
            _loading = false;
            FormatChanged();
        }

        void ReadFormatFromControls()
        {
            Format.Separator = (FieldSeparator)Math.Max(0, _sep.SelectedIndex);
            Format.DecimalComma = _comma.Checked;
            Format.SkipLines = (int)_skip.Value;
            if (_fieldCombos.Count > 0)
                Format.Fields = _fieldCombos.Select(c => (PointField)Math.Max(0, c.SelectedIndex)).ToList();
            // Quitar columnas ignoradas finales
            while (Format.Fields.Count > 0 && Format.Fields[Format.Fields.Count - 1] == PointField.Ignorar) Format.Fields.RemoveAt(Format.Fields.Count - 1);
        }

        void FormatChanged()
        {
            if (_loading) return;
            Format.Separator = (FieldSeparator)Math.Max(0, _sep.SelectedIndex);
            Format.DecimalComma = _comma.Checked;
            Format.SkipLines = (int)_skip.Value;

            var rows = _lines.Where(l => !string.IsNullOrWhiteSpace(l)).Take(60).Select(SplitForPreview).ToList();
            int ncol = Math.Max(1, rows.Count == 0 ? 1 : rows.Max(r => r.Count));
            ncol = Math.Min(ncol, 30);

            // Combos de asignación
            _cols.SuspendLayout();
            _cols.Controls.Clear();
            _fieldCombos.Clear();
            for (int i = 0; i < ncol; i++)
            {
                var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 95 };
                cb.Items.AddRange(FieldNames);
                cb.SelectedIndex = i < Format.Fields.Count ? (int)Format.Fields[i] : 0;
                cb.SelectedIndexChanged += (s, e) => { ReadFormatFromControls(); Preview(rows, ncol); };
                var p = new Panel { Width = 100, Height = 46 };
                p.Controls.Add(new Label { Text = "Columna " + (i + 1), Top = 0, Left = 2, AutoSize = true, ForeColor = Color.DimGray });
                cb.Top = 18; cb.Left = 2;
                p.Controls.Add(cb);
                _cols.Controls.Add(p);
                _fieldCombos.Add(cb);
            }
            _cols.ResumeLayout();
            ReadFormatFromControls();
            Preview(rows, ncol);
        }

        /// <summary>Como se leerá la línea: con espacios, el código final admite espacios ("ALB I").</summary>
        List<string> SplitForPreview(string line)
        {
            var parts = PointFile.Split(line, Format.Separator);
            int ci = Format.Fields.LastIndexOf(PointField.Codigo);
            if (Format.Separator == FieldSeparator.Espacios && ci >= 0 && ci == Format.Fields.Count - 1 && parts.Count > ci + 1)
                parts = parts.Take(ci).Concat(new[] { string.Join(" ", parts.Skip(ci)) }).ToList();
            return parts;
        }

        void Preview(List<List<string>> rows, int ncol)
        {
            _grid.Columns.Clear();
            _grid.Rows.Clear();
            for (int i = 0; i < ncol; i++)
            {
                var f = i < _fieldCombos.Count ? (PointField)Math.Max(0, _fieldCombos[i].SelectedIndex) : PointField.Ignorar;
                _grid.Columns.Add("c" + i, (i + 1) + ": " + FieldNames[(int)f]);
            }
            int skip = (int)_skip.Value;
            for (int r = 0; r < rows.Count; r++)
            {
                var vals = new object[ncol];
                for (int i = 0; i < ncol; i++) vals[i] = i < rows[r].Count ? rows[r][i] : "";
                int idx = _grid.Rows.Add(vals);
                if (r < skip) _grid.Rows[idx].DefaultCellStyle.ForeColor = Color.Silver;
            }
            var errors = new List<string>();
            var pts = PointFile.Parse(_lines, Format, errors);
            bool hasX = Format.Fields.Contains(PointField.X), hasY = Format.Fields.Contains(PointField.Y);
            _status.Text = !hasX || !hasY
                ? "Asigne al menos las columnas X e Y."
                : string.Format("Vista previa: {0} puntos válidos, {1} líneas con error (de las primeras {2} líneas). Formato {3}.",
                    pts.Count, errors.Count, _lines.Length, Format.FieldsString);
            _status.ForeColor = errors.Count > 0 || !hasX || !hasY ? Color.DarkRed : Color.DarkGreen;
        }

        void Accept()
        {
            ReadFormatFromControls();
            if (!File.Exists(FilePath))
            {
                MessageBox.Show(this, "Seleccione un fichero existente.", Text);
                return;
            }
            if (!Format.Fields.Contains(PointField.X) || !Format.Fields.Contains(PointField.Y))
            {
                MessageBox.Show(this, "Debe asignar las columnas X e Y.", Text);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
