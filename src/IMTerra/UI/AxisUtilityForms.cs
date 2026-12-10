using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Cuadro «Distancias entre Ejes» (spec 062, §78.1): rango, intervalo y desplazamiento del eje principal, desplazamiento del secundario y eje al que es perpendicular la distancia.</summary>
    public class AxisDistancesForm : Form
    {
        readonly TextBox _pk1 = new TextBox(), _pk2 = new TextBox(), _off1 = new TextBox(), _interval = new TextBox(), _off2 = new TextBox();
        readonly RadioButton _principal = new RadioButton { Text = "Principal", AutoSize = true }, _secondary = new RadioButton { Text = "Secundario", AutoSize = true };
        readonly Label _err = new Label();
        readonly double _mainStart, _mainEnd;
        public DistanceRequest Request { get; private set; }

        public AxisDistancesForm(double mainStart, double mainEnd, double secStart, double secEnd, DistanceRequest last)
        {
            _mainStart = mainStart; _mainEnd = mainEnd;
            TraceUi.Setup(this, "Distancias entre Ejes", 390, 290);
            var g1 = new GroupBox { Text = "Eje Principal (I)", Left = 10, Top = 8, Width = 180, Height = 140 };
            string[] l1 = { "PK Inicial", "PK Final", "Desplazamiento", "Intervalo" };
            var t1 = new[] { _pk1, _pk2, _off1, _interval };
            for (int i = 0; i < 4; i++) { g1.Controls.Add(new Label { Text = l1[i], Left = 8, Top = 24 + 28 * i, Width = 100 }); t1[i].SetBounds(108, 21 + 28 * i, 64, 23); g1.Controls.Add(t1[i]); }
            Controls.Add(g1);
            var g2 = new GroupBox { Text = "Eje Secundario (II)", Left = 198, Top = 8, Width = 180, Height = 140 };
            g2.Controls.Add(new Label { Text = "PK Inicial", Left = 8, Top = 24, Width = 85 }); g2.Controls.Add(new Label { Text = TraceUi.F3(secStart), Left = 108, Top = 24, Width = 62 });
            g2.Controls.Add(new Label { Text = "PK Final", Left = 8, Top = 52, Width = 85 }); g2.Controls.Add(new Label { Text = TraceUi.F3(secEnd), Left = 108, Top = 52, Width = 62 });
            g2.Controls.Add(new Label { Text = "Desplazamiento", Left = 8, Top = 80, Width = 100 }); _off2.SetBounds(108, 77, 64, 23); g2.Controls.Add(_off2);
            Controls.Add(g2);
            var g3 = new GroupBox { Text = "Distancia perpendicular al eje", Left = 10, Top = 154, Width = 368, Height = 50 };
            _principal.Left = 20; _principal.Top = 20; _secondary.Left = 160; _secondary.Top = 20;
            g3.Controls.Add(_principal); g3.Controls.Add(_secondary);
            Controls.Add(g3);
            _pk1.Text = TraceUi.F3(last.StartPk); _pk2.Text = TraceUi.F3(last.EndPk); _off1.Text = TraceUi.F3(last.MainOffset);
            _interval.Text = TraceUi.F3(last.Interval); _off2.Text = TraceUi.F3(last.SecondaryOffset);
            _principal.Checked = last.Mode == DistanceMode.Principal; _secondary.Checked = last.Mode == DistanceMode.Secondary;
            _err.SetBounds(10, 208, 368, 16); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            var ok = TraceUi.Btn(this, "Aceptar", 12, 228, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 108, 228, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        void Accept()
        {
            double a, b, o1, iv, o2;
            if (!TraceUi.TryParse(_pk1.Text, out a) || !TraceUi.TryParse(_pk2.Text, out b) || a > b || a < _mainStart - 1e-9 || b > _mainEnd + 1e-9) { _err.Text = "PKs del eje principal invalidos"; return; }
            if (!TraceUi.TryParse(_off1.Text, out o1) || !TraceUi.TryParse(_off2.Text, out o2)) { _err.Text = "Desplazamiento no válido."; return; }
            if (!TraceUi.TryParse(_interval.Text, out iv) || iv <= 0) { _err.Text = "Intervalo no válido."; return; }
            Request = new DistanceRequest { StartPk = a, EndPk = b, Interval = iv, MainOffset = o1, SecondaryOffset = o2, Mode = _secondary.Checked ? DistanceMode.Secondary : DistanceMode.Principal };
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Un eje del «Conjunto de Ejes»: el eje, su rasante (todavía no hay) y de dónde viene.</summary>
    public sealed class AxisSetItem
    {
        public PlanAxis Axis;
        /// <summary>Ruta del fichero o manejador del dibujo (para no repetir un eje).</summary>
        public string Key;
        public string Source;
    }

    /// <summary>Qué hacer al cerrar «Conjunto de Ejes».</summary>
    public enum AxisSetAction { Ok, Cancel, AddFromDrawing }

    /// <summary>
    /// Cuadro «Conjunto de Ejes» (spec 062, D-4; §78.2): lista Eje / Rasante con <i>Añadir del dibujo…</i> (se cierra para designar sobre el dibujo y se
    /// reabre), <i>Añadir ficheros…</i> (ficheros .EJE), <i>Borrar Eje…</i>; las rasantes no existen todavía y sus botones están desactivados.
    /// </summary>
    public class AxisSetForm : Form
    {
        readonly ListView _list = new ListView { View = View.Details, FullRowSelect = true, MultiSelect = true, HideSelection = false };
        readonly Label _err = new Label();
        public readonly List<AxisSetItem> Items;
        public AxisSetAction Action { get; private set; }
        /// <summary>Lee un .EJE (lo da el comando; el cuadro no conoce el CAD).</summary>
        public Func<string, PlanAxis> FileLoader;

        public AxisSetForm(List<AxisSetItem> items)
        {
            Items = items;
            TraceUi.Setup(this, "Conjunto de Ejes", 520, 360);
            _list.SetBounds(10, 10, 495, 190);
            _list.Columns.Add("Eje", 150); _list.Columns.Add("Rasante", 90); _list.Columns.Add("Origen", 240);
            Controls.Add(_list);
            TraceUi.Btn(this, "Añadir del dibujo…", 10, 208, 120, () => { Action = AxisSetAction.AddFromDrawing; DialogResult = DialogResult.Retry; Close(); });
            TraceUi.Btn(this, "Añadir ficheros…", 136, 208, 115, AddFiles);
            TraceUi.Btn(this, "Borrar Eje…", 257, 208, 90, Remove);
            TraceUi.Btn(this, "Cambiar Rasante…", 10, 238, 120, () => { }).Enabled = false;
            TraceUi.Btn(this, "Borrar Rasante…", 136, 238, 115, () => { }).Enabled = false;
            Controls.Add(new Label { Text = "Las rasantes todavía no están disponibles (la cota se muestra como «-»).", Left = 12, Top = 270, Width = 490, ForeColor = SystemColors.GrayText });
            _err.SetBounds(10, 290, 495, 16); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            var ok = TraceUi.Btn(this, "Aceptar", 12, 314, 90, () => { Action = AxisSetAction.Ok; DialogResult = DialogResult.OK; Close(); });
            var cancel = TraceUi.Btn(this, "Cancelar", 108, 314, 90, () => { Action = AxisSetAction.Cancel; DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
            Refill();
        }

        void Refill()
        {
            Items.Sort((p, q) => string.Compare(p.Axis.Name, q.Axis.Name, StringComparison.OrdinalIgnoreCase));
            _list.Items.Clear();
            foreach (var it in Items) _list.Items.Add(new ListViewItem(new[] { it.Axis.Name, "-", it.Source }));
        }

        void AddFiles()
        {
            _err.Text = "";
            using (var dlg = new OpenFileDialog { Title = "Seleccione un conjunto de Ejes/Segmentos", Filter = "Fichero de Eje o Segmento (*.eje;*.seg)|*.eje;*.seg", Multiselect = true })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                foreach (var path in dlg.FileNames)
                {
                    if (path.EndsWith(".seg", StringComparison.OrdinalIgnoreCase)) { _err.Text = "Los ficheros .SEG no se leen todavía (necesitan rasante): " + Path.GetFileName(path); continue; }
                    if (Items.Any(i => string.Equals(i.Key, path, StringComparison.OrdinalIgnoreCase))) continue;
                    try { Items.Add(new AxisSetItem { Axis = FileLoader(path), Key = path, Source = path }); }
                    catch (Exception ex) { _err.Text = Path.GetFileName(path) + ": " + ex.Message; }
                }
            }
            Refill();
        }

        void Remove()
        {
            var idx = _list.SelectedIndices.Cast<int>().OrderByDescending(i => i).ToList();
            foreach (int i in idx) Items.RemoveAt(i);
            Refill();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Qué hacer al cerrar «Interseccion de Ejes».</summary>
    public enum AxisInterAction { Close, Locate, Draw, DrawAll }

    /// <summary>Cuadro «Interseccion de Ejes» (spec 062, §78.2): la rejilla de cruces con <i>Localizar</i>, <i>Dibujar</i>, <i>Dibujar Todo</i> e <i>Imprimir…</i> (fichero CSV).</summary>
    public class AxisInterResultForm : Form
    {
        readonly DataGridView _grid = new DataGridView();
        readonly ListingTable _table;
        readonly string[][] _cells;
        public AxisInterAction Action { get; private set; } = AxisInterAction.Close;
        public int Selected { get { return _grid.CurrentRow == null ? -1 : _grid.CurrentRow.Index; } }

        public AxisInterResultForm(ListingTable table)
        {
            _table = table; _cells = table.Format(false);
            TraceUi.Setup(this, "Interseccion de Ejes", 780, 380);
            _grid.SetBounds(10, 10, 755, 270);
            _grid.ReadOnly = true; _grid.AllowUserToAddRows = false; _grid.AllowUserToDeleteRows = false; _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; _grid.MultiSelect = false; _grid.BackgroundColor = SystemColors.Window;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            foreach (var c in table.Columns)
            {
                var col = new DataGridViewTextBoxColumn { HeaderText = c.Header, SortMode = DataGridViewColumnSortMode.NotSortable, AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells, MinimumWidth = 50 };
                col.DefaultCellStyle.Alignment = c.Align == ListingAlign.Right ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
                _grid.Columns.Add(col);
            }
            foreach (var row in _cells) _grid.Rows.Add(row.Cast<object>().ToArray());
            Controls.Add(_grid);
            TraceUi.Btn(this, "Localizar", 10, 290, 100, () => Finish(AxisInterAction.Locate));
            TraceUi.Btn(this, "Dibujar", 116, 290, 100, () => Finish(AxisInterAction.Draw));
            TraceUi.Btn(this, "Dibujar Todo", 222, 290, 110, () => Finish(AxisInterAction.DrawAll));
            TraceUi.Btn(this, "Imprimir…", 338, 290, 100, Print);
            var ok = TraceUi.Btn(this, "Aceptar", 12, 328, 90, () => { Action = AxisInterAction.Close; DialogResult = DialogResult.OK; Close(); });
            var cancel = TraceUi.Btn(this, "Cancelar", 108, 328, 90, () => { Action = AxisInterAction.Close; DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        void Finish(AxisInterAction a)
        {
            if (a != AxisInterAction.DrawAll && Selected < 0) return;
            Action = a; DialogResult = DialogResult.Retry; Close();
        }

        /// <summary>El listado como texto separado por tabuladores (la cabecera y las filas).</summary>
        public string AsText()
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join("\t", _table.Columns.Select(c => c.Header)));
            foreach (var r in _cells) sb.AppendLine(string.Join("\t", r));
            return sb.ToString();
        }

        void Print()
        {
            using (var dlg = new SaveFileDialog { Title = "Listado de intersecciones", Filter = "Texto (*.txt)|*.txt|CSV (*.csv)|*.csv", FileName = "intersecciones.txt" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string text = dlg.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? AsText().Replace('\t', ';') : AsText();
                File.WriteAllText(dlg.FileName, text, new UTF8Encoding(true));
            }
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Cuadro «Dibujo de Interseccion de Ejes» (spec 062, §78.2): escala, altura de texto, capa y las dos casillas.</summary>
    public class AxisInterDrawForm : Form
    {
        readonly ComboBox _scale = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
        readonly TextBox _height = new TextBox();
        readonly ComboBox _layer = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
        readonly CheckBox _erase = new CheckBox { Text = "Borrar intersecciones anteriores", AutoSize = true };
        readonly CheckBox _ends = new CheckBox { Text = "Incluir extremos de los ejes", AutoSize = true };
        readonly Label _err = new Label();
        public double Scale, TextHeight; public string Layer; public bool EraseOld, IncludeEnds;

        public AxisInterDrawForm(AxisUtilSettings s, IEnumerable<string> layers)
        {
            TraceUi.Setup(this, "Dibujo de Interseccion de Ejes", 340, 220);
            Controls.Add(new Label { Text = "Escala", Left = 12, Top = 16, Width = 50 });
            _scale.SetBounds(66, 13, 90, 23); _scale.Items.AddRange(new object[] { "100", "200", "500", "1000", "2000", "5000" }); _scale.Text = s.DrawScale.ToString("0.###", TraceUi.Inv); Controls.Add(_scale);
            Controls.Add(new Label { Text = "Alt. Texto", Left = 172, Top = 16, Width = 62 });
            _height.SetBounds(238, 13, 85, 23); _height.Text = TraceUi.F3(s.DrawTextHeight); Controls.Add(_height);
            Controls.Add(new Label { Text = "Capa", Left = 12, Top = 48, Width = 50 });
            _layer.SetBounds(66, 45, 257, 23); foreach (var l in layers) _layer.Items.Add(l); _layer.Text = s.DrawLayer; Controls.Add(_layer);
            _erase.Left = 14; _erase.Top = 80; _erase.Checked = s.DrawEraseOld; Controls.Add(_erase);
            _ends.Left = 14; _ends.Top = 106; _ends.Checked = s.DrawIncludeEnds; Controls.Add(_ends);
            _err.SetBounds(10, 132, 312, 16); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            var ok = TraceUi.Btn(this, "Aceptar", 12, 156, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 108, 156, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        void Accept()
        {
            if (!TraceUi.TryParse(_scale.Text, out Scale) || Scale <= 0) { _err.Text = "Escala no válida."; return; }
            if (!TraceUi.TryParse(_height.Text, out TextHeight) || TextHeight <= 0) { _err.Text = "Altura no válida."; return; }
            Layer = _layer.Text.Trim(); if (Layer.Length == 0) { _err.Text = "Falta la capa."; return; }
            EraseOld = _erase.Checked; IncludeEnds = _ends.Checked;
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }
}
