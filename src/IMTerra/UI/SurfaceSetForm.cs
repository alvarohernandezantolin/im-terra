using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Cad;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Ventana «Superficies del trabajo» (spec 042, RF-7): tabla con el nombre, la función, el color, la visibilidad y el origen de cada superficie, y los botones
    /// Añadir la actual, Añadir fichero, Quitar, Subir y Bajar. La primera superficie visible es la de referencia.
    /// </summary>
    public class SurfaceSetForm : Form
    {
        readonly DataGridView _grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        readonly Label _msg = new Label { AutoSize = false, Height = 40, Dock = DockStyle.Bottom, ForeColor = Color.DimGray };
        readonly Func<string> _currentName;

        /// <summary>El conjunto tal como queda al aceptar (lanza <see cref="ArgumentException"/> si hay nombres no válidos o repetidos).</summary>
        public SurfaceSet Result { get { return Pull(); } }

        public SurfaceSetForm(SurfaceSet start, Func<string> currentSurfaceName)
        {
            _currentName = currentSurfaceName;
            Text = "Superficies del trabajo";
            Width = 780; Height = 460;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre", HeaderText = "Nombre", FillWeight = 24 });
            var fn = new DataGridViewComboBoxColumn { Name = "Funcion", HeaderText = "Función", FillWeight = 16 };
            fn.Items.AddRange("Original", "Actual", "Proyecto", "Otra");
            _grid.Columns.Add(fn);
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Color", HeaderText = "Color (1-255)", FillWeight = 10 });
            _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Visible", HeaderText = "Visible", FillWeight = 8 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Origen", HeaderText = "Origen", FillWeight = 12, ReadOnly = true });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Ruta", HeaderText = "Fichero", FillWeight = 40, ReadOnly = true });
            _grid.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && _grid.Columns[e.ColumnIndex].Name == "Color")
                {
                    int c;
                    if (int.TryParse(Convert.ToString(e.Value), out c) && c > 0 && c < 256) { var col = AciColor(c); e.CellStyle.BackColor = col; e.CellStyle.ForeColor = col.GetBrightness() > 0.5f ? Color.Black : Color.White; }
                }
            };
            foreach (var s in start.Items) AddRow(s);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(6, 6, 6, 0) };
            bar.Controls.Add(Btn("Añadir la actual", 120, (s, e) => AddCurrent()));
            bar.Controls.Add(Btn("Añadir fichero…", 120, (s, e) => AddFile()));
            bar.Controls.Add(Btn("Quitar", 70, (s, e) => RemoveRow()));
            bar.Controls.Add(Btn("Subir", 60, (s, e) => Move(-1)));
            bar.Controls.Add(Btn("Bajar", 60, (s, e) => Move(1)));
            var ok = new Button { Text = "Aceptar", Width = 90, DialogResult = DialogResult.None };
            ok.Click += (s, e) => { try { Pull(); DialogResult = DialogResult.OK; } catch (ArgumentException ex) { _msg.Text = ex.Message; _msg.ForeColor = Color.Firebrick; } };
            var cancel = new Button { Text = "Cancelar", Width = 90, DialogResult = DialogResult.Cancel };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            bottom.Controls.Add(cancel); bottom.Controls.Add(ok);
            _msg.Text = "La primera superficie visible es la de referencia: las demás se comparan con ella. Los colores son los del CAD (3 verde y 13 granate, como el programa de referencia).";
            Controls.Add(_grid); Controls.Add(_msg); Controls.Add(bottom); Controls.Add(bar);
            AcceptButton = ok; CancelButton = cancel;
        }

        static Button Btn(string text, int width, EventHandler click) { var b = new Button { Text = text, Width = width, Height = 26 }; b.Click += click; return b; }

        static Color AciColor(int aci) { return CadUtil.AciColor((short)aci); }

        static string FunctionText(SurfaceFunction f) { return f == SurfaceFunction.Original ? "Original" : f == SurfaceFunction.Current ? "Actual" : f == SurfaceFunction.Project ? "Proyecto" : "Otra"; }

        void AddRow(WorkSurface s)
        {
            int i = _grid.Rows.Add(s.Name, FunctionText(s.Function), s.Color.ToString(), s.Visible, s.Origin == SurfaceOrigin.Current ? "Actual" : s.Origin == SurfaceOrigin.Drawing ? "Dibujo" : "Fichero", s.Path ?? "");
            _grid.Rows[i].Tag = s.Origin;
        }

        void AddCurrent()
        {
            string n = _currentName != null ? _currentName() : null;
            if (string.IsNullOrEmpty(n)) { Say("No hay superficie actual: use ITSUPACT o ITSUPCREAR."); return; }
            var set = Pull(false);
            string name = n; int k = 2;
            while (set.Find(name) != null) name = n + " " + k++;
            var s = new WorkSurface { Name = name, Origin = SurfaceOrigin.Current, Function = SurfaceFunction.Current, Color = set.NextColor() };
            AddRow(s);
        }

        void AddFile()
        {
            using (var dlg = new OpenFileDialog { Filter = "Superficies (*.sup;*.xml;*.mde;*.tif;*.asc)|*.sup;*.xml;*.mde;*.tif;*.tiff;*.asc|Todos los ficheros|*.*", Title = "Fichero de superficie", Multiselect = true })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                var set = Pull(false);
                foreach (string f in dlg.FileNames)
                {
                    var s = set.AddFile(f);
                    AddRow(s);
                }
            }
        }

        void RemoveRow() { if (_grid.CurrentRow != null) _grid.Rows.Remove(_grid.CurrentRow); }

        void Move(int d)
        {
            var r = _grid.CurrentRow;
            if (r == null) return;
            int j = r.Index + d;
            if (j < 0 || j >= _grid.Rows.Count) return;
            var vals = r.Cells.Cast<DataGridViewCell>().Select(c => c.Value).ToArray();
            var tag = r.Tag;
            var other = _grid.Rows[j];
            for (int c = 0; c < r.Cells.Count; c++) { object t = r.Cells[c].Value; r.Cells[c].Value = other.Cells[c].Value; other.Cells[c].Value = t; }
            r.Tag = other.Tag; other.Tag = tag;
            _grid.CurrentCell = _grid.Rows[j].Cells[0];
        }

        void Say(string m) { _msg.Text = m; _msg.ForeColor = Color.Firebrick; }

        SurfaceSet Pull(bool strict = true)
        {
            var set = new SurfaceSet();
            foreach (DataGridViewRow r in _grid.Rows)
            {
                string name = Convert.ToString(r.Cells["Nombre"].Value) ?? "";
                SurfaceFunction fn = SurfaceFunction.Other;
                string ft = Convert.ToString(r.Cells["Funcion"].Value);
                foreach (SurfaceFunction x in Enum.GetValues(typeof(SurfaceFunction))) if (FunctionText(x) == ft) fn = x;
                int col;
                if (!int.TryParse(Convert.ToString(r.Cells["Color"].Value), out col) || col < 1 || col > 255 || col == 7)
                {
                    if (strict) throw new ArgumentException("El color de «" + name + "» debe ser un número de 1 a 255 (no el 7).");
                    col = set.NextColor();
                }
                var s = new WorkSurface { Name = name, Function = fn, Color = col, Visible = r.Cells["Visible"].Value is bool && (bool)r.Cells["Visible"].Value, Path = Convert.ToString(r.Cells["Ruta"].Value) ?? "", Origin = r.Tag is SurfaceOrigin ? (SurfaceOrigin)r.Tag : SurfaceOrigin.File };
                if (strict) set.Add(s);
                else { try { set.Add(s); } catch (ArgumentException) { } }
            }
            return set;
        }
    }
}
