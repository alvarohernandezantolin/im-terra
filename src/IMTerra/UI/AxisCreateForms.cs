using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Lo que pide «Recortar Eje» al cerrarse: aceptar, anular o designar un PK en el dibujo («&lt;»).</summary>
    public enum AxisTrimAction { Cancel, Ok, PickStart, PickEnd }

    /// <summary>Cuadro «Recortar Eje» de el programa de referencia (spec 060, §76.7): P.K. Inicial y P.K. Final, cada uno con «&lt;» para designarlo.</summary>
    public class AxisTrimForm : Form
    {
        readonly TextBox _a = new TextBox(), _b = new TextBox();
        readonly Label _err = new Label();
        public double StartPk, EndPk;
        public AxisTrimAction Action = AxisTrimAction.Cancel;

        public AxisTrimForm(double startPk, double endPk)
        {
            TraceUi.Setup(this, "Recortar Eje", 300, 170);
            Controls.Add(new Label { Text = "P.K. Inicial", Left = 12, Top = 17, Width = 90 }); _a.SetBounds(110, 14, 110, 23); Controls.Add(_a);
            Controls.Add(new Label { Text = "P.K. Final", Left = 12, Top = 47, Width = 90 }); _b.SetBounds(110, 44, 110, 23); Controls.Add(_b);
            TraceUi.Btn(this, "<", 228, 13, 40, () => Finish(AxisTrimAction.PickStart));
            TraceUi.Btn(this, "<", 228, 43, 40, () => Finish(AxisTrimAction.PickEnd));
            _err.SetBounds(10, 76, 280, 18); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            _a.Text = startPk.ToString("0.###", TraceUi.Inv); _b.Text = endPk.ToString("0.###", TraceUi.Inv);
            var ok = TraceUi.Btn(this, "Aceptar", 12, 100, 90, () => Finish(AxisTrimAction.Ok));
            var cancel = TraceUi.Btn(this, "Anular", 108, 100, 90, () => { Action = AxisTrimAction.Cancel; DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        void Finish(AxisTrimAction a)
        {
            if (!TraceUi.TryParse(_a.Text, out StartPk) || !TraceUi.TryParse(_b.Text, out EndPk)) { _err.Text = "P.K. no válido."; return; }
            Action = a; DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Cuadro «Dibujar Eje» tras cada tramo (§76.2): Azimut, Radio, Parámetro y Longitud, y ☐ <i>No mostrar esta ventana</i>.</summary>
    public class AxisDrawForm : Form
    {
        readonly CheckBox _hide = new CheckBox { Text = "No mostrar esta ventana", AutoSize = true };
        public bool DontShow { get { return _hide.Checked; } }

        public AxisDrawForm(DrawnPart p)
        {
            TraceUi.Setup(this, "Dibujar Eje", 300, 220);
            int y = 14;
            Add("Azimut", TraceUi.F4(p.Azimuth), ref y); Add("Radio", TraceUi.F3(p.Radius), ref y);
            Add("Parámetro", TraceUi.F3(p.Parameter), ref y); Add("Longitud", TraceUi.F3(p.Length), ref y);
            _hide.Left = 12; _hide.Top = y + 2; Controls.Add(_hide);
            var ok = TraceUi.Btn(this, "Aceptar", 12, 150, 90, () => { DialogResult = DialogResult.OK; Close(); });
            var cancel = TraceUi.Btn(this, "Anular", 108, 150, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        void Add(string label, string value, ref int y)
        {
            Controls.Add(new Label { Text = label, Left = 12, Top = y + 3, Width = 90 });
            Controls.Add(new TextBox { Left = 110, Top = y, Width = 110, Text = value, ReadOnly = true });
            y += 28;
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Una fila de «Localizar Eje»: un eje del dibujo.</summary>
    public sealed class AxisSearchRow
    {
        public string Name; public double StartPk, EndPk, Length; public object Id;
    }

    public enum AxisSearchAction { Close, ZoomAxis, ZoomPk, List }

    /// <summary>
    /// «Localizar Eje» de el programa de referencia (spec 060, RF-8; §76.6): los ejes del dibujo con su PK inicial, PK final y longitud; <i>Zoom al Eje</i>,
    /// <i>Zoom al P.K.</i> con <i>Radio del Zoom</i> y <i>Listar Eje…</i>. Se cierra con la acción pedida y el comando la ejecuta y lo reabre.
    /// </summary>
    public class AxisSearchForm : Form
    {
        readonly DataGridView _grid = new DataGridView();
        readonly TextBox _pk = new TextBox(), _radius = new TextBox();
        readonly Label _err = new Label();
        readonly List<AxisSearchRow> _rows;
        public AxisSearchAction Action = AxisSearchAction.Close;
        public int Selected = -1;
        public double Pk, ZoomRadius;

        public AxisSearchForm(List<AxisSearchRow> rows, int selected, double pk, double radius)
        {
            _rows = rows;
            TraceUi.Setup(this, "Localizar Eje", 460, 360);
            _grid.SetBounds(10, 10, 430, 140); _grid.ReadOnly = true; _grid.AllowUserToAddRows = false; _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; _grid.MultiSelect = false; _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.Columns.Add("c0", "Eje"); _grid.Columns.Add("c1", "PK Inicial"); _grid.Columns.Add("c2", "PK Final"); _grid.Columns.Add("c3", "Longitud");
            foreach (var r in rows) _grid.Rows.Add(r.Name, TraceUi.F3(r.StartPk), TraceUi.F3(r.EndPk), TraceUi.F3(r.Length));
            Controls.Add(_grid);
            if (selected >= 0 && selected < rows.Count) _grid.Rows[selected].Selected = true;
            TraceUi.Btn(this, "Listar Eje...", 10, 158, 205, () => Finish(AxisSearchAction.List));
            TraceUi.Btn(this, "Zoom al Eje", 235, 158, 205, () => Finish(AxisSearchAction.ZoomAxis));
            var g = new GroupBox { Left = 10, Top = 198, Width = 430, Height = 80 };
            g.Controls.Add(new Label { Text = "P.K.", Left = 10, Top = 20, Width = 100 }); _pk.SetBounds(120, 17, 120, 23); g.Controls.Add(_pk);
            g.Controls.Add(new Label { Text = "Radio del Zoom", Left = 10, Top = 50, Width = 100 }); _radius.SetBounds(120, 47, 120, 23); g.Controls.Add(_radius);
            var z = new Button { Text = "Zoom al P.K.", Left = 270, Top = 32, Width = 150, Height = 28 }; z.Click += (o, e) => Finish(AxisSearchAction.ZoomPk); g.Controls.Add(z);
            Controls.Add(g);
            _pk.Text = pk.ToString("0.###", TraceUi.Inv); _radius.Text = radius.ToString("0.###", TraceUi.Inv);
            _err.SetBounds(10, 284, 430, 18); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            var close = TraceUi.Btn(this, "Cancelar", 350, 306, 90, () => { Action = AxisSearchAction.Close; DialogResult = DialogResult.Cancel; Close(); });
            CancelButton = close;
        }

        void Finish(AxisSearchAction a)
        {
            Selected = _grid.SelectedRows.Count > 0 ? _grid.SelectedRows[0].Index : -1;
            if (Selected < 0 && a != AxisSearchAction.Close) { _err.Text = "Seleccione un eje."; return; }
            if (!TraceUi.TryParse(_pk.Text, out Pk)) { _err.Text = "El P.K. no es correcto"; return; }
            if (!TraceUi.TryParse(_radius.Text, out ZoomRadius) || ZoomRadius <= 0) { _err.Text = "El radio de Zoom no es correcto"; return; }
            Action = a; DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>«Editar Alineacion» de un vértice con curva: radio y parámetros A de la clotoide de entrada y de salida (0 = sin clotoide).</summary>
    public class AxisVertexForm : Form
    {
        readonly TextBox _r = new TextBox(), _a1 = new TextBox(), _a2 = new TextBox();
        readonly Label _err = new Label();
        public double Radius, A1, A2;

        public AxisVertexForm(double radius, double a1, double a2)
        {
            TraceUi.Setup(this, "Editar Alineacion", 320, 200);
            Row("Radio", _r, 14); Row("Parámetro de entrada", _a1, 44); Row("Parámetro de salida", _a2, 74);
            Controls.Add(new Label { Text = "0 = sin clotoide; radio 0 = dos rectas", Left = 12, Top = 104, Width = 290, ForeColor = SystemColors.GrayText });
            _err.SetBounds(10, 124, 300, 18); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            _r.Text = TraceUi.F3(radius); _a1.Text = TraceUi.F3(a1); _a2.Text = TraceUi.F3(a2);
            var ok = TraceUi.Btn(this, "Aceptar", 12, 150, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 108, 150, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        void Row(string label, TextBox t, int y)
        {
            Controls.Add(new Label { Text = label, Left = 12, Top = y + 3, Width = 140 }); t.SetBounds(160, y, 120, 23); Controls.Add(t);
        }

        void Accept()
        {
            if (!TraceUi.TryParse(_r.Text, out Radius) || !TraceUi.TryParse(_a1.Text, out A1) || !TraceUi.TryParse(_a2.Text, out A2) || Radius < 0 || A1 < 0 || A2 < 0)
            { _err.Text = "Valor no válido."; return; }
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>
    /// «Entrada de Eje» de el programa de referencia (spec 060, RF-3; §76.3): la tabla de nodos (Alin, P.K., Coord. X, Coord. Y, Azimut, Radio, Param., Longitud) que
    /// recalcula al teclear. Se editan el radio, el parámetro y la longitud de cada nodo; en el primero también el PK, la X y la Y; el azimut, en el
    /// primero o tras una recta. <i>Borrar</i> suprime el nodo elegido.
    /// </summary>
    public class AxisEntryForm : Form
    {
        readonly AxisEntryTable _t;
        readonly DataGridView _grid = new DataGridView();
        readonly TextBox _speed = new TextBox(), _cat = new TextBox();
        readonly Label _err = new Label();
        public double Speed; public string Category;
        public AxisEntryTable Table { get { return _t; } }
        /// <summary>true si se ha cambiado algún nodo (spec 062c, P-3: las alineaciones de un .EJE solo se conservan si no se toca nada).</summary>
        public bool Modified { get; private set; }

        public AxisEntryForm(AxisEntryTable table)
        {
            _t = table;
            TraceUi.Setup(this, "Entrada de Eje", 720, 460);
            Controls.Add(new Label { Text = "Velocidad", Left = 10, Top = 12, Width = 70 }); _speed.SetBounds(82, 9, 70, 23); Controls.Add(_speed);
            Controls.Add(new Label { Text = "Fichero Instruccion", Left = 170, Top = 12, Width = 120 }); _cat.SetBounds(292, 9, 200, 23); Controls.Add(_cat);
            _speed.Text = table.Speed.ToString("0.###", TraceUi.Inv); _cat.Text = table.Category;
            _grid.SetBounds(10, 40, 690, 330); _grid.AllowUserToAddRows = false; _grid.AllowUserToDeleteRows = false; _grid.RowHeadersVisible = true;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            foreach (var h in new[] { "Alin", "P.K.", "Coord. X", "Coord. Y", "Azimut", "Radio", "Param.", "Longitud" }) _grid.Columns.Add("c" + h, h);
            _grid.Columns[0].ReadOnly = true;
            _grid.CellBeginEdit += (o, e) => { e.Cancel = !Editable(e.RowIndex, e.ColumnIndex); };
            _grid.CellEndEdit += (o, e) => Commit(e.RowIndex, e.ColumnIndex);
            Controls.Add(_grid);
            _err.SetBounds(10, 376, 690, 18); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            TraceUi.Btn(this, "Borrar", 10, 398, 90, () => { if (_grid.CurrentCell != null) { _t.Delete(_grid.CurrentCell.RowIndex); Modified = true; Fill(); } });
            // spec 062c (RF-6): los botones del panel del editor de ejes de el programa de referencia
            TraceUi.Btn(this, "Insertar...", 106, 398, 90, Insert);
            TraceUi.Btn(this, "Desplazar P.K....", 202, 398, 120, Shift);
            TraceUi.Btn(this, "Invertir", 328, 398, 90, () => Do(() => _t.Reverse()));
            var ok = TraceUi.Btn(this, "Aceptar", 520, 398, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 616, 398, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
            Fill();
        }

        bool Editable(int row, int col)
        {
            if (col >= 5) return true;                      // radio, parámetro y longitud
            if (row == 0) return col >= 1;                  // PK, X, Y y azimut del primer nodo
            return col == 4 && _t.Rows[row - 1].Radius == 0 && _t.Rows[row - 1].Parameter == 0; // azimut tras una recta
        }

        void Fill()
        {
            _grid.Rows.Clear();
            for (int i = 0; i < _t.Rows.Count; i++)
            {
                var r = _t.Rows[i]; bool last = i == _t.Rows.Count - 1;
                string kind = last ? "" : r.Parameter > 0 ? "Clt" : r.Radius != 0 ? "Cur" : "Rec";
                _grid.Rows.Add(kind, TraceUi.F3(r.Pk), TraceUi.F3(r.X), TraceUi.F3(r.Y), TraceUi.F4(r.Azimuth), TraceUi.F3(r.Radius), TraceUi.F3(r.Parameter), TraceUi.F3(r.Length));
            }
        }

        double Cell(int row, int col)
        {
            double v; string s = Convert.ToString(_grid.Rows[row].Cells[col].Value, CultureInfo.InvariantCulture);
            if (!TraceUi.TryParse(s, out v)) throw new ArgumentException("Valor no válido.");
            return v;
        }

        /// <summary>Aplica un cambio a la tabla y la vuelve a llenar; un error se muestra sin cerrar.</summary>
        void Do(Action a)
        {
            _err.Text = "";
            try { a(); Modified = true; }
            catch (ArgumentException ex) { _err.Text = ex.Message; }
            Fill();
        }

        /// <summary>*Insertar…*: un tramo al final con radio, parámetro y longitud (los del último tramo por defecto; P-5).</summary>
        void Insert()
        {
            var last = _t.Rows.Count >= 2 ? _t.Rows[_t.Rows.Count - 2] : new EntryRow { Length = 100 };
            using (var f = new Form())
            {
                TraceUi.Setup(f, "Insertar tramo al final", 300, 150);
                var boxes = new TextBox[3]; string[] labels = { "Radio", "Parámetro", "Longitud" }; double[] defs = { last.Radius, last.Parameter, last.Length };
                for (int k = 0; k < 3; k++)
                {
                    f.Controls.Add(new Label { Text = labels[k], Left = 10, Top = 14 + 28 * k, Width = 110 });
                    boxes[k] = new TextBox { Left = 130, Top = 10 + 28 * k, Width = 156, Text = defs[k].ToString("0.###", TraceUi.Inv) };
                    f.Controls.Add(boxes[k]);
                }
                var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Left = 110, Top = 112, Width = 86, Height = 28 };
                var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Left = 200, Top = 112, Width = 86, Height = 28 };
                f.Controls.Add(ok); f.Controls.Add(cancel); f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(this) != DialogResult.OK) return;
                double rad, par, len;
                if (!TraceUi.TryParse(boxes[0].Text, out rad) || !TraceUi.TryParse(boxes[1].Text, out par) || !TraceUi.TryParse(boxes[2].Text, out len)) { _err.Text = "Valor no válido."; return; }
                Do(() => _t.Append(rad, par, par > 0 ? double.NaN : len));
            }
        }

        /// <summary>*Desplazar P.K.…*: el nuevo PK inicial.</summary>
        void Shift()
        {
            double pk;
            if (!TraceUi.AskNumber(this, "Desplazar P.K.", "P.K. inicial", _t.Rows[0].Pk, out pk)) return;
            Do(() => _t.ShiftPk(pk));
        }

        void Commit(int row, int col)
        {
            _err.Text = "";
            Modified = true;
            try
            {
                var r = _t.Rows[row];
                if (col == 4 && row > 0) _t.SetAzimuth(row, Cell(row, 4));
                else if (col >= 1 && col <= 4) _t.SetStart(Cell(0, 2), Cell(0, 3), Cell(0, 4), Cell(0, 1));
                else
                {
                    double rad = Cell(row, 5), par = Cell(row, 6), len = Cell(row, 7);
                    if (par > 0) _t.SetData(row, rad, par, double.NaN);
                    else if (len > 0) _t.SetData(row, rad, par, len);
                    else { r.Radius = rad; r.Parameter = par; r.Length = len; }
                }
            }
            catch (ArgumentException ex) { _err.Text = ex.Message; }
            Fill();
        }

        void Accept()
        {
            if (!TraceUi.TryParse(_speed.Text, out Speed) || Speed < 0) { _err.Text = "Velocidad no válida."; return; }
            if (_t.Rows.Count < 2) { _err.Text = "El eje necesita al menos un tramo."; return; }
            Category = _cat.Text.Trim(); _t.Speed = Speed; _t.Category = Category;
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }
}
