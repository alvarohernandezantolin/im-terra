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
    /// miles de filas se abra al instante. La tabla en el dibujo la crea quien abre la ventana si <see cref="DrawTableRequested"/>. Con varias
    /// tablas, cada una en su pestaña; los botones actúan sobre la activa (<see cref="SelectedTable"/>).
    /// </summary>
    public class ListingForm : Form
    {
        readonly ListingTable[] _tables;
        readonly string[][][] _allCells;
        readonly ListingOptions _opt;
        readonly TabControl _tabs;

        /// <summary>El usuario pulsó «Tabla en el dibujo» (la ventana se ha cerrado con Aceptar).</summary>
        public bool DrawTableRequested { get; private set; }

        /// <summary>La tabla de la pestaña activa (con una sola tabla, esa): la que copian, guardan o dibujan los botones (spec 062d, P-5).</summary>
        public ListingTable SelectedTable { get { return _tables[_tabs == null ? 0 : Math.Max(0, _tabs.SelectedIndex)]; } }

        ListingTable _table { get { return SelectedTable; } }
        string[][] _cells { get { return _allCells[_tabs == null ? 0 : Math.Max(0, _tabs.SelectedIndex)]; } }

        public ListingForm(ListingTable table, ListingOptions options) : this(new[] { table }, options, table.Title) { }

        /// <summary>Varias tablas, una por pestaña, como el visor de listados de el programa de referencia (spec 062d, D-9).</summary>
        public ListingForm(System.Collections.Generic.IList<ListingTable> tables, ListingOptions options, string title)
        {
            if (tables == null || tables.Count == 0) throw new ArgumentException("No hay tablas que mostrar.");
            _tables = new ListingTable[tables.Count];
            _allCells = new string[tables.Count][][];
            for (int k = 0; k < tables.Count; k++) { _tables[k] = tables[k]; _allCells[k] = tables[k].Format(options.DecimalComma); }
            _opt = options;

            Text = tables.Count == 1 ? tables[0].Title + " (" + tables[0].Rows.Count + " filas)" : title;
            Width = 820;
            Height = 560;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            ShowIcon = false;
            Font = new Font("Segoe UI", 9f);

            Control body;
            if (tables.Count == 1) body = Grid(0);
            else
            {
                _tabs = new TabControl { Dock = DockStyle.Fill };
                for (int k = 0; k < tables.Count; k++)
                {
                    var page = new TabPage(tables[k].Title + " (" + tables[k].Rows.Count + ")");
                    page.Controls.Add(Grid(k));
                    _tabs.TabPages.Add(page);
                }
                body = _tabs;
            }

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

            Controls.Add(body);
            Controls.Add(buttons);
        }

        /// <summary>Rejilla virtual de solo lectura de la tabla <paramref name="k"/>.</summary>
        DataGridView Grid(int k)
        {
            var table = _tables[k]; var cells = _allCells[k];
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, VirtualMode = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, BackgroundColor = SystemColors.Window,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
            };
            grid.DefaultCellStyle.Font = new Font("Consolas", 9f);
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
                grid.Columns.Add(col);
            }
            grid.RowCount = cells.Length;
            grid.CellValueNeeded += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < cells.Length && e.ColumnIndex >= 0 && e.ColumnIndex < cells[e.RowIndex].Length)
                    e.Value = cells[e.RowIndex][e.ColumnIndex];
            };
            return grid;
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
