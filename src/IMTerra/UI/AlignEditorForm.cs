using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Lo que pide el cuadro del editor al cerrarse: aceptar, cancelar o algo que se hace en el dibujo y vuelve al cuadro (P-3).</summary>
    public enum AlignEditorAction { Cancel, Accept, InsertBeforePick, InsertAfterPick, PickP1, PickP2, PickP3, Draw }

    /// <summary>Estado del editor entre aperturas del cuadro (P-3).</summary>
    public sealed class AlignEditorState
    {
        public AlignmentEditor Editor;
        public string Name = "Eje1";
        public double Speed = 80;
        public string Category = "Generica";
        public int Row;
        public bool ShowLengths, AutoCalc = true, Dirty;
        public int Tab;
    }

    /// <summary>
    /// Cuadro «Cálculo de Alineaciones» (spec 058, RF-5 y RF-6; §74.1 de el programa de referencia): Velocidad e Instrucción; pestaña «Alineaciones» con la tabla
    /// (Tipo en desplegable, celdas activas según el tipo, cabecera roja en la fila que no se calcula y su motivo en la línea de estado);
    /// pestaña «Eje» con los elementos calculados; Subir, Bajar, Insertar antes/después (por tipo o designando un elemento), Borrar, Invertir,
    /// Fijar, Designar P1/P2/P3, Abrir, Guardar, Dibujar, A/L, Calcular, Aceptar y Cancelar; y la vista previa con la alineación elegida.
    /// Sin el botón *A1 A2* (D-4).
    /// </summary>
    public class AlignEditorForm : Form
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly AlignEditorState _s;
        readonly TextBox _speed = new TextBox(), _cat = new TextBox();
        readonly TabControl _tabs = new TabControl();
        readonly DataGridView _grid = new DataGridView(), _axis = new DataGridView();
        readonly Panel _view = new Panel();
        readonly Label _status = new Label();
        readonly CheckBox _calc = new CheckBox { Text = "Calcular", AutoSize = true };
        readonly Button _al;
        bool _filling;
        public AlignEditorAction Action = AlignEditorAction.Cancel;
        public AlignEditorState State { get { return _s; } }

        static readonly string[] Cols = { "Tipo", "Radio", "A1", "A2", "X(P1)", "Y(P1)", "X(P2)", "Y(P2)", "Retranqueo", "Longitud", "Long.(Acoplado)", "X(P3)", "Y(P3)" };

        public AlignEditorForm(AlignEditorState state)
        {
            _s = state;
            TraceUi.Setup(this, "Cálculo de Alineaciones", 1180, 560);
            Controls.Add(new Label { Text = "Velocidad:", Left = 10, Top = 14, Width = 66 });
            _speed.SetBounds(78, 10, 80, 23); Controls.Add(_speed);
            Controls.Add(new Label { Text = "Instrucción:", Left = 180, Top = 14, Width = 76 });
            _cat.SetBounds(258, 10, 300, 23); Controls.Add(_cat);
            _speed.Text = _s.Speed.ToString("0.###", Inv); _cat.Text = _s.Category;
            _speed.Leave += (o, e) => { double v; if (TraceUi.TryParse(_speed.Text, out v)) _s.Speed = v; };
            _cat.Leave += (o, e) => _s.Category = _cat.Text.Trim();

            _tabs.SetBounds(10, 42, 760, 400);
            var t1 = new TabPage("Alineaciones"); var t2 = new TabPage("Eje");
            _tabs.TabPages.Add(t1); _tabs.TabPages.Add(t2);
            Controls.Add(_tabs);
            SetupGrid(_grid, false); _grid.Dock = DockStyle.Fill; t1.Controls.Add(_grid);
            SetupGrid(_axis, true); _axis.Dock = DockStyle.Fill; t2.Controls.Add(_axis);
            var tipo = new DataGridViewComboBoxColumn { HeaderText = "Tipo", Width = 150, FlatStyle = FlatStyle.Flat, DisplayStyleForCurrentCellOnly = true };
            foreach (var k in AlignmentCodes.Kinds) tipo.Items.Add(AlignmentCodes.Name(k));
            _grid.Columns.Add(tipo);
            for (int c = 1; c < Cols.Length; c++) _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Cols[c], Width = c <= 3 ? 62 : c <= 7 ? 88 : 72, SortMode = DataGridViewColumnSortMode.NotSortable });
            foreach (var h in new[] { "Alin.", "Tipo", "P.K.", "Coord. X", "Coord. Y", "Azimut", "Radio", "Parámetro", "Longitud" })
                _axis.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, Width = h.StartsWith("Coord") ? 100 : 70, SortMode = DataGridViewColumnSortMode.NotSortable });
            _grid.CellEndEdit += (o, e) => CellEdited(e.RowIndex, e.ColumnIndex);
            _grid.CurrentCellDirtyStateChanged += (o, e) => { if (_grid.CurrentCell is DataGridViewComboBoxCell) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            _grid.CellValueChanged += (o, e) => { if (!_filling && e.ColumnIndex == 0 && e.RowIndex >= 0) CellEdited(e.RowIndex, 0); };
            _grid.SelectionChanged += (o, e) => { if (!_filling && _grid.CurrentCell != null) { _s.Row = _grid.CurrentCell.RowIndex; ShowStatus(); _view.Invalidate(); } };
            _grid.DataError += (o, e) => { e.ThrowException = false; };
            _tabs.SelectedIndexChanged += (o, e) => _s.Tab = _tabs.SelectedIndex;

            int bx = 782, by = 64;
            Action<string, System.Action> side = (text, a) => { TraceUi.Btn(this, text, bx, by, 118, a); by += 32; };
            side("Subir", () => Do(() => { _s.Editor.MoveUp(_s.Row); _s.Row = Math.Max(0, _s.Row - 1); }));
            side("Insertar antes", () => InsertKind(true));
            side("Insertar antes <", () => Close(AlignEditorAction.InsertBeforePick));
            side("Borrar", () => Do(() => { _s.Editor.Remove(_s.Row); _s.Row = Math.Max(0, Math.Min(_s.Row, _s.Editor.Rows.Count - 1)); }));
            side("Insertar después", () => InsertKind(false));
            side("Insertar después <", () => Close(AlignEditorAction.InsertAfterPick));
            side("Bajar", () => Do(() => { _s.Editor.MoveDown(_s.Row); _s.Row = Math.Min(_s.Editor.Rows.Count - 1, _s.Row + 1); }));
            side("Invertir", () => Do(() => _s.Editor.Invert(_s.Row)));
            side("Fijar", Fix);
            side("Designar P1 <", () => Close(AlignEditorAction.PickP1));
            side("Designar P2 <", () => Close(AlignEditorAction.PickP2));
            side("Designar P3 <", () => Close(AlignEditorAction.PickP3));
            _view.SetBounds(908, 64, 262, 378); _view.BackColor = Previews.Background;
            _view.Paint += (o, e) => PaintView(e.Graphics);
            Controls.Add(_view);

            _status.SetBounds(10, 448, 1160, 20); _status.ForeColor = Color.Firebrick; Controls.Add(_status);
            int y = 476;
            TraceUi.Btn(this, "Abrir...", 10, y, 90, Open);
            TraceUi.Btn(this, "Guardar...", 106, y, 90, Save);
            TraceUi.Btn(this, "Dibujar", 202, y, 90, () => Close(AlignEditorAction.Draw));
            _al = TraceUi.Btn(this, "A/L", 298, y, 90, () => { _s.ShowLengths = !_s.ShowLengths; Fill(); });
            _calc.Left = 400; _calc.Top = y + 5; _calc.Checked = _s.AutoCalc; Controls.Add(_calc);
            _calc.CheckedChanged += (o, e) => { _s.AutoCalc = _calc.Checked; if (_s.AutoCalc) Recalc(); };
            TraceUi.Btn(this, "Calcular", 486, y, 90, Recalc);
            TraceUi.Btn(this, "Aceptar", 884, y, 90, () => Close(AlignEditorAction.Accept));
            var cancel = TraceUi.Btn(this, "Cancelar", 980, y, 90, CancelEdit);
            CancelButton = cancel;
            _tabs.SelectedIndex = Math.Max(0, Math.Min(1, _s.Tab));
            Recalc();
        }

        static void SetupGrid(DataGridView g, bool readOnly)
        {
            g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.AllowUserToResizeRows = false;
            g.RowHeadersWidth = 44; g.ReadOnly = readOnly; g.SelectionMode = DataGridViewSelectionMode.CellSelect; g.MultiSelect = false;
            g.BackgroundColor = SystemColors.Window; g.EditMode = DataGridViewEditMode.EditOnEnter;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing; g.ColumnHeadersHeight = 24;
            g.DefaultCellStyle.Font = new Font("Segoe UI", 8.5f);
        }

        static string Num(double v) { return double.IsNaN(v) ? "" : v.ToString("0.000", Inv); }

        void Do(System.Action a)
        {
            try { a(); _s.Dirty = true; } catch (Exception ex) { _status.Text = ex.Message; }
            if (_s.AutoCalc) Recalc(); else Fill();
        }

        void Recalc()
        {
            if (_s.Editor.Rows.Count > 0) _s.Editor.Evaluate(); else _s.Editor.Last = null;
            Fill();
        }

        void InsertKind(bool before)
        {
            using (var f = new Form())
            {
                TraceUi.Setup(f, before ? "Insertar antes" : "Insertar despues", 360, 96);
                f.Controls.Add(new Label { Text = "Tipo", Left = 10, Top = 16, Width = 40 });
                var cb = new ComboBox { Left = 56, Top = 12, Width = 290, DropDownStyle = ComboBoxStyle.DropDownList };
                foreach (var k in AlignmentCodes.Kinds) cb.Items.Add(AlignmentCodes.Name(k));
                cb.SelectedIndex = 0; f.Controls.Add(cb);
                var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Left = 160, Top = 56, Width = 90, Height = 28 };
                var no = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Left = 256, Top = 56, Width = 90, Height = 28 };
                f.Controls.Add(ok); f.Controls.Add(no); f.AcceptButton = ok; f.CancelButton = no;
                if (f.ShowDialog(this) != DialogResult.OK) return;
                int at = _s.Editor.Rows.Count == 0 ? 0 : before ? _s.Row : _s.Row + 1;
                Do(() => { _s.Editor.Insert(at, AlignmentCodes.Kinds[cb.SelectedIndex]); _s.Row = at; });
            }
        }

        void Fix()
        {
            string msg;
            if (_s.Editor.Fix(_s.Row, out msg)) { _s.Dirty = true; if (_s.AutoCalc) Recalc(); else Fill(); }
            else _status.Text = msg;
        }

        void CellEdited(int r, int c)
        {
            if (_filling || r < 0 || r >= _s.Editor.Rows.Count) return;
            var a = _s.Editor.Rows[r];
            var cell = _grid.Rows[r].Cells[c];
            if (c == 0)
            {
                int k = Array.IndexOf(AlignmentCodes.Kinds.Select(AlignmentCodes.Name).ToArray(), cell.Value as string);
                if (k >= 0 && AlignmentCodes.Kinds[k] != a.Kind) { a.Kind = AlignmentCodes.Kinds[k]; _s.Dirty = true; }
            }
            else
            {
                string t = (cell.Value as string ?? Convert.ToString(cell.Value, Inv) ?? "").Trim();
                double v = double.NaN;
                if (t.Length > 0 && !TraceUi.TryParse(t, out v)) { _status.Text = "Valor no válido: " + t; Fill(); return; }
                if ((c == 2 || c == 3) && _s.ShowLengths && !double.IsNaN(v))
                {
                    double r0 = Math.Abs(a.Radius);
                    v = v <= 0 || double.IsNaN(r0) || r0 == 0 ? 0 : Math.Sqrt(v * r0); // L → A = √(L·R)
                }
                switch (c)
                {
                    case 1: a.Radius = v; break;
                    case 2: a.A1 = double.IsNaN(v) ? 0 : v; break;
                    case 3: a.A2 = double.IsNaN(v) ? 0 : v; break;
                    case 4: a.X1 = v; break;
                    case 5: a.Y1 = v; break;
                    case 6: a.X2 = v; break;
                    case 7: a.Y2 = v; break;
                    case 8: a.Offset = double.IsNaN(v) ? 0 : v; break;
                    case 9: a.Length = double.IsNaN(v) ? 0 : v; break;
                    case 10: a.CoupledLength = double.IsNaN(v) ? 0 : v; break;
                    case 11: a.X3 = v; break;
                    case 12: a.Y3 = v; break;
                }
                _s.Dirty = true;
            }
            if (_s.AutoCalc) BeginInvoke((System.Action)Recalc); else BeginInvoke((System.Action)Fill);
        }

        void Fill()
        {
            _filling = true;
            try
            {
                _al.Text = _s.ShowLengths ? "L/A" : "A/L";
                _grid.Columns[2].HeaderText = _s.ShowLengths ? "L1" : "A1";
                _grid.Columns[3].HeaderText = _s.ShowLengths ? "L2" : "A2";
                var rows = _s.Editor.Rows;
                if (_grid.Rows.Count != rows.Count) { _grid.Rows.Clear(); if (rows.Count > 0) _grid.Rows.Add(rows.Count); }
                for (int i = 0; i < rows.Count; i++)
                {
                    var a = rows[i]; var gr = _grid.Rows[i];
                    bool p1, p2, off, len, cpl; AlignmentCodes.Columns(a.Kind, out p1, out p2, out off, out len, out cpl);
                    gr.HeaderCell.Value = (i + 1).ToString(Inv);
                    var st = _s.Editor.State(i);
                    gr.HeaderCell.Style.BackColor = st == AlignmentRowState.Error || (!AlignmentCodes.Supported(a.Kind)) ? Color.Red : st == AlignmentRowState.Pending ? Color.Gainsboro : SystemColors.Control;
                    gr.Cells[0].Value = AlignmentCodes.Name(a.Kind);
                    double r0 = Math.Abs(a.Radius);
                    Func<double, string> AorL = A => _s.ShowLengths ? (double.IsNaN(r0) || r0 == 0 ? "" : Num(A * A / r0)) : Num(A);
                    object[] vals = { Num(a.Radius), AorL(a.A1), AorL(a.A2), p1 ? Num(a.X1) : "", p1 ? Num(a.Y1) : "", p2 ? Num(a.X2) : "", p2 ? Num(a.Y2) : "",
                        off ? Num(a.Offset) : "", len ? Num(a.Length) : "", cpl ? Num(a.CoupledLength) : "",
                        a.Kind == AlignmentKind.Fixed3P ? Num(a.X3) : "", a.Kind == AlignmentKind.Fixed3P ? Num(a.Y3) : "" };
                    bool[] on = { true, true, true, p1, p1, p2, p2, off, len, cpl, a.Kind == AlignmentKind.Fixed3P, a.Kind == AlignmentKind.Fixed3P };
                    for (int c = 0; c < vals.Length; c++)
                    {
                        var cell = gr.Cells[c + 1];
                        cell.Value = vals[c];
                        cell.ReadOnly = !on[c];
                        cell.Style.BackColor = on[c] ? SystemColors.Window : Color.Gainsboro;
                    }
                }
                if (rows.Count > 0)
                {
                    _s.Row = Math.Max(0, Math.Min(_s.Row, rows.Count - 1));
                    _grid.CurrentCell = _grid.Rows[_s.Row].Cells[0];
                }
                FillAxis();
                ShowStatus();
            }
            finally { _filling = false; }
            _view.Invalidate();
        }

        void FillAxis()
        {
            _axis.Rows.Clear();
            var sol = _s.Editor.Last;
            if (sol == null || !sol.Ok) return;
            for (int k = 0; k < sol.Axis.Elements.Count; k++)
            {
                var e = sol.Axis.Elements[k];
                string tipo = e.Kind == AxisKind.Line ? "Rec" : e.Kind == AxisKind.Arc ? "Cur" : "Clt";
                _axis.Rows.Add((sol.Owner[k] + 1).ToString(Inv), tipo, e.Pk.ToString("0.000", Inv), e.X.ToString("0.000", Inv), e.Y.ToString("0.000", Inv),
                    e.Azimuth.ToString("0.0000", Inv), e.Kind == AxisKind.Line ? "0.000" : e.Radius.ToString("0.000", Inv),
                    e.Kind == AxisKind.Clothoid ? e.ClothoidA.ToString("0.000", Inv) : "0.000", e.Length.ToString("0.000", Inv));
            }
        }

        void ShowStatus()
        {
            var sol = _s.Editor.Last;
            if (_s.Editor.Rows.Count == 0) { _status.Text = "Inserte alineaciones (Insertar antes / Insertar después)."; return; }
            if (sol == null) { _status.Text = "Sin calcular."; return; }
            if (sol.Ok) { _status.ForeColor = Color.DarkGreen; _status.Text = "Eje calculado: " + sol.Axis.Elements.Count + " elementos, longitud " + sol.Axis.Length.ToString("0.000", Inv) + " m."; return; }
            _status.ForeColor = Color.Firebrick;
            _status.Text = "Alineación " + (sol.FailedIndex + 1) + ": " + sol.Message;
        }

        void PaintView(Graphics g)
        {
            g.Clear(Previews.Background);
            var sol = _s.Editor.Last;
            if (sol == null || !sol.Ok) return;
            var els = sol.Axis.Elements.Select(e => TraceElement.FromAxisElement(e)).ToList();
            var P = Previews.DrawTrace(g, new Rectangle(0, 0, _view.Width, _view.Height), els, null, null, null, 14);
            using (var pen = new Pen(Color.White, 4f) { LineJoin = LineJoin.Round })
                for (int k = 0; k < els.Count; k++)
                    if (sol.Owner[k] == _s.Row)
                    {
                        var pts = els[k].Sample(Math.Max(els[k].Length / 60, 1e-6)).Select(p => P(p[0], p[1])).ToArray();
                        if (pts.Length >= 2) g.DrawLines(pen, pts);
                    }
        }

        void Open()
        {
            using (var dlg = new OpenFileDialog { Title = "Fichero de Eje", Filter = "Eje de REF (*.EJE, *.ALN)|*.EJE;*.ALN|Todos (*.*)|*.*" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var ed = AlignEditorFiles.Open(dlg.FileName, _s);
                    _s.Editor = ed; _s.Row = 0; _s.Dirty = false;
                    _speed.Text = _s.Speed.ToString("0.###", Inv); _cat.Text = _s.Category;
                    _grid.Rows.Clear();
                    Recalc();
                }
                catch (Exception ex) { _status.Text = ex.Message; }
            }
        }

        void Save()
        {
            bool ok = _s.Editor.Last != null && _s.Editor.Last.Ok;
            using (var dlg = new SaveFileDialog { Title = "Guardar alineaciones", Filter = ok ? "Eje de REF (*.EJE)|*.EJE|Ficheros (*.ALN)|*.ALN" : "Ficheros (*.ALN)|*.ALN", FileName = _s.Name })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { _status.ForeColor = Color.DarkGreen; _status.Text = AlignEditorFiles.Save(dlg.FileName, _s); }
                catch (Exception ex) { _status.ForeColor = Color.Firebrick; _status.Text = ex.Message; }
            }
        }

        void CancelEdit()
        {
            if (_s.Dirty && MessageBox.Show(this, "Se perderán los cambios. ¿Quiere continuar?", "Cálculo de Alineaciones", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Close(AlignEditorAction.Cancel);
        }

        void Close(AlignEditorAction a)
        {
            _grid.EndEdit();
            double v; if (TraceUi.TryParse(_speed.Text, out v)) _s.Speed = v;
            _s.Category = _cat.Text.Trim();
            if (a == AlignEditorAction.Accept)
            {
                Recalc();
                if (_s.Editor.Last == null || !_s.Editor.Last.Ok) { _status.Text = "No se puede aceptar: " + _status.Text; return; }
            }
            Action = a;
            DialogResult = a == AlignEditorAction.Cancel ? DialogResult.Cancel : DialogResult.OK;
            Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Abrir y guardar del editor (spec 058, RF-2 y RF-6): .EJE con alineaciones, .EJE sin ellas (como fijas, D-2) o .ALN.</summary>
    public static class AlignEditorFiles
    {
        public static AlignmentEditor Open(string path, AlignEditorState s)
        {
            if (string.Equals(Path.GetExtension(path), ".ALN", StringComparison.OrdinalIgnoreCase))
                return new AlignmentEditor(AlnFile.Read(path), 0);
            var axis = AxisEje.Read(path);
            s.Name = axis.Name; s.Speed = axis.Speed; s.Category = axis.Category;
            if (axis.Alignments.Count > 0) return new AlignmentEditor(axis.Alignments, axis.StartPk);
            string msg;
            var ed = AlignmentEditor.FromAxis(axis, out msg);
            if (ed == null) throw new InvalidOperationException(msg);
            return ed;
        }

        /// <summary>Guarda como .EJE (si se calcula) o .ALN según la extensión; devuelve el mensaje.</summary>
        public static string Save(string path, AlignEditorState s)
        {
            if (string.Equals(Path.GetExtension(path), ".ALN", StringComparison.OrdinalIgnoreCase))
            {
                AlnFile.Write(path, s.Editor.Rows);
                return s.Editor.Rows.Count + " alineaciones guardadas en " + path;
            }
            var sol = s.Editor.Evaluate();
            if (!sol.Ok) throw new InvalidOperationException("El eje no se puede calcular (alineación " + (sol.FailedIndex + 1) + ": " + sol.Message + "): guárdelo como .ALN.");
            var axis = sol.Axis; axis.Name = s.Name; axis.Speed = s.Speed; axis.Category = s.Category;
            AxisEje.Write(axis, path, true);
            return "Eje guardado en " + path + " (" + axis.Elements.Count + " elementos y " + axis.Alignments.Count + " alineaciones)";
        }
    }
}
