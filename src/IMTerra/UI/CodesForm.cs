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
    /// Ventana «Listado de códigos diferentes» (spec 055, RF-9): número de puntos, código, si está en la BDC y su descripción; *Añadir a BDC*
    /// (los elegidos), *Añadir todos a BDC* (los que no están), *Guardar texto…*, *Guardar CSV…* y *Cerrar*. Quien la abre decide dónde se
    /// escribe la BDC (<see cref="AddToBdc"/>: devuelve la tabla de la BDC tras añadir, o <c>null</c> si no se añadió nada).
    /// </summary>
    public class CodesForm : Form
    {
        readonly List<DistinctCode> _list;
        readonly ListingOptions _opt;
        readonly DataGridView _grid = new DataGridView();
        readonly Label _info = new Label();
        string _bdcName;

        public Func<IList<DistinctCode>, IList<CodeEntry>> AddToBdc;

        public CodesForm(List<DistinctCode> list, string bdcName, ListingOptions options)
        {
            _list = list; _opt = options ?? new ListingOptions(); _bdcName = bdcName ?? "";
            Text = "Listado de códigos diferentes";
            Width = 720; Height = 520;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; ShowIcon = false; ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);

            _grid.Dock = DockStyle.Fill;
            _grid.ReadOnly = true;
            _grid.AllowUserToAddRows = false; _grid.AllowUserToDeleteRows = false; _grid.AllowUserToResizeRows = false;
            _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.MultiSelect = true;
            _grid.BackgroundColor = SystemColors.Window;
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "N. Puntos", Width = 80, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", Width = 160 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "En BDC", Width = 70 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Descripción en BDC", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            Fill();

            _info.Dock = DockStyle.Bottom; _info.Height = 34; _info.Padding = new Padding(6, 4, 6, 0);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var close = new Button { Text = "Cerrar", DialogResult = DialogResult.Cancel, Width = 90 };
            var text = new Button { Text = "Guardar texto...", Width = 115 };
            var csv = new Button { Text = "Guardar CSV...", Width = 105 };
            var addAll = new Button { Text = "Añadir todos a BDC", Width = 135 };
            var add = new Button { Text = "Añadir a BDC", Width = 105 };
            add.Click += (s, e) => Add(_grid.SelectedRows.Cast<DataGridViewRow>().Select(r => _list[r.Index]).Where(d => !d.InBdc).ToList(), "Ninguno de los códigos elegidos falta en la BDC.");
            addAll.Click += (s, e) => Add(_list.Where(d => !d.InBdc).ToList(), "Todos los códigos están ya en la BDC.");
            text.Click += (s, e) => Save("Listado de texto (*.prn;*.txt)|*.prn;*.txt", ".prn", p => ListingText.Write(p, DistinctCodes.ToListing(_list), _opt.DecimalComma));
            csv.Click += (s, e) => Save("CSV (*.csv)|*.csv", ".csv", p => ListingCsv.Write(p, DistinctCodes.ToListing(_list), _opt.CsvSeparator, _opt.DecimalComma, _opt.CsvHeader));
            buttons.Controls.Add(close); buttons.Controls.Add(text); buttons.Controls.Add(csv); buttons.Controls.Add(addAll); buttons.Controls.Add(add);
            CancelButton = close;
            Controls.Add(_grid); Controls.Add(_info); Controls.Add(buttons);
            UpdateInfo();
        }

        void Fill()
        {
            _grid.Rows.Clear();
            foreach (var d in _list) _grid.Rows.Add(d.Count, d.Code, d.InBdc ? "Sí" : "No", d.Description ?? "");
        }

        void UpdateInfo()
        {
            int missing = _list.Count(d => !d.InBdc);
            _info.Text = _list.Count + " códigos distintos; " + missing + " no están en la BDC" + (_bdcName.Length > 0 ? " (" + _bdcName + ")." : ".");
        }

        void Add(List<DistinctCode> items, string none)
        {
            if (items.Count == 0) { MessageBox.Show(this, none, "IM-Terra"); return; }
            if (AddToBdc == null) return;
            IList<CodeEntry> table;
            try { table = AddToBdc(items); }
            catch (Exception ex) { MessageBox.Show(this, "No se pudo escribir la BDC:\n" + ex.Message, "IM-Terra", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (table == null) return;
            DistinctCodes.Refresh(_list, table);
            Fill(); UpdateInfo();
        }

        /// <summary>Cambia el nombre de la BDC que se muestra (tras crear la propia).</summary>
        public void SetBdcName(string name) { _bdcName = name ?? ""; UpdateInfo(); }

        void Save(string filter, string ext, Action<string> write)
        {
            using (var dlg = new SaveFileDialog { Filter = filter, DefaultExt = ext.TrimStart('.'), Title = "Guardar el listado", OverwritePrompt = true, FileName = "codigos_diferentes" + ext })
            {
                if (!string.IsNullOrEmpty(_opt.LastFolder) && Directory.Exists(_opt.LastFolder)) dlg.InitialDirectory = _opt.LastFolder;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { write(dlg.FileName); _opt.LastFolder = Path.GetDirectoryName(dlg.FileName); MessageBox.Show(this, "Listado guardado en " + dlg.FileName, "IM-Terra"); }
                catch (Exception ex) { MessageBox.Show(this, "No se pudo guardar el listado:\n" + ex.Message, "IM-Terra", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        /// <summary>Captura de la ventana para la sonda (fuera de la pantalla).</summary>
        internal static Bitmap Snapshot(List<DistinctCode> list, string bdcName)
        {
            using (var f = new CodesForm(list, bdcName, null) { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000) })
            {
                f.Show();
                Application.DoEvents();
                var bmp = new Bitmap(f.Width, f.Height);
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                f.Hide();
                return bmp;
            }
        }
    }
}
