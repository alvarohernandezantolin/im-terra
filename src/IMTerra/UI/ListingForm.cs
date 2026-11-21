using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Ventana de listado (spec 009, RF-5): el listado formateado en una rejilla de solo lectura, con Copiar (al portapapeles,
    /// separado por tabuladores), Tabla en el dibujo, Guardar CSV y Guardar texto. La rejilla es virtual para que un listado de
    /// miles de filas se abra al instante. La tabla en el dibujo la crea quien abre la ventana si <see cref="DrawTableRequested"/>.
    /// </summary>
    public class ListingForm : Form
    {
        readonly ListingTable _table;
        readonly ListingOptions _opt;
        readonly string[][] _cells;
        readonly DataGridView _grid = new DataGridView();

        /// <summary>El usuario pulsó «Tabla en el dibujo» (la ventana se ha cerrado con Aceptar).</summary>
        public bool DrawTableRequested { get; private set; }

        public ListingForm(ListingTable table, ListingOptions options)
        {
            _table = table;
            _opt = options;
            _cells = table.Format(options.DecimalComma);

            Text = table.Title + " (" + table.Rows.Count + " filas)";
            Width = 820;
            Height = 560;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            ShowIcon = false;
            Font = new Font("Segoe UI", 9f);

            _grid.Dock = DockStyle.Fill;
            _grid.ReadOnly = true;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.RowHeadersVisible = false;
            _grid.VirtualMode = true;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.BackgroundColor = SystemColors.Window;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            _grid.DefaultCellStyle.Font = new Font("Consolas", 9f);
            foreach (var c in table.Columns)
            {
                var col = new DataGridViewTextBoxColumn
                {
                    HeaderText = c.Header,
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells,
                    MinimumWidth = 50
                };
                col.DefaultCellStyle.Alignment = c.Align == ListingAlign.Right ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
                col.HeaderCell.Style.Alignment = col.DefaultCellStyle.Alignment;
                _grid.Columns.Add(col);
            }
            _grid.RowCount = _cells.Length;
            _grid.CellValueNeeded += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _cells.Length && e.ColumnIndex >= 0 && e.ColumnIndex < _cells[e.RowIndex].Length)
                    e.Value = _cells[e.RowIndex][e.ColumnIndex];
            };

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var close = new Button { Text = "Cerrar", DialogResult = DialogResult.Cancel, Width = 90 };
            var draw = new Button { Text = "Tabla en el dibujo", Width = 130 };
            var text = new Button { Text = "Guardar texto...", Width = 120 };
            var csv = new Button { Text = "Guardar CSV...", Width = 110 };
            var copy = new Button { Text = "Copiar", Width = 80 };
            draw.Click += (s, e) => { DrawTableRequested = true; DialogResult = DialogResult.OK; Close(); };
            text.Click += (s, e) => Save("Listado de texto (*.prn;*.txt)|*.prn;*.txt", ".prn", p => ListingText.Write(p, _table, _opt.DecimalComma));
            csv.Click += (s, e) => Save("CSV (*.csv)|*.csv", ".csv", p => ListingCsv.Write(p, _table, _opt.CsvSeparator, _opt.DecimalComma, _opt.CsvHeader));
            copy.Click += (s, e) => CopyToClipboard();
            buttons.Controls.Add(close);
            buttons.Controls.Add(draw);
            buttons.Controls.Add(text);
            buttons.Controls.Add(csv);
            buttons.Controls.Add(copy);
            CancelButton = close;

            Controls.Add(_grid);
            Controls.Add(buttons);
        }

        void CopyToClipboard()
        {
            var sb = new StringBuilder();
            for (int c = 0; c < _table.Columns.Count; c++) sb.Append(c > 0 ? "\t" : "").Append(_table.Columns[c].Header);
            sb.Append("\r\n");
            foreach (var row in _cells) sb.Append(string.Join("\t", row)).Append("\r\n");
            try { Clipboard.SetText(sb.ToString()); }
            catch (Exception ex) { MessageBox.Show(this, "No se pudo copiar al portapapeles: " + ex.Message, "IM-Terra"); }
        }

        void Save(string filter, string ext, Action<string> write)
        {
            using (var dlg = new SaveFileDialog { Filter = filter, DefaultExt = ext.TrimStart('.'), Title = "Guardar el listado", OverwritePrompt = true })
            {
                string name = (_table.Title ?? "listado").Replace(' ', '_').ToLowerInvariant() + ext;
                dlg.FileName = name;
                if (!string.IsNullOrEmpty(_opt.LastFolder) && Directory.Exists(_opt.LastFolder)) dlg.InitialDirectory = _opt.LastFolder;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    write(dlg.FileName);
                    _opt.LastFolder = Path.GetDirectoryName(dlg.FileName);
                    MessageBox.Show(this, "Listado guardado en " + dlg.FileName, "IM-Terra");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "No se pudo guardar el listado (¿está abierto en otro programa?):\n" + ex.Message, "IM-Terra", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }
}
