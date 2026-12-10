using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// «Revisar Rasante» (spec 063, RF-6, D-7): tabla de vértices de una rasante (PK, Cota, Kv, Tangente, Flecha, Pendiente), como el editor externo de
    /// el editor del programa de referencia (<c>VerticalAlignmentEditor.exe</c>, §82), con Insertar, Borrar, Desplazar P.K., Desplazar cotas e Invertir sobre <see cref="GradeEdit"/>.
    /// PK, Cota y Kv se editan en la tabla; la tangente y la flecha se recalculan. Aceptar devuelve la rasante (<see cref="Result"/>); Guardar .RAS…
    /// la escribe sin cerrar.
    /// </summary>
    public class GradeEntryForm : Form
    {
        readonly DataGridView _grid = new DataGridView();
        readonly Label _msg = new Label();
        GradeLine _line;
        bool _filling;

        public GradeLine Result { get; private set; }
        public bool Modified { get; private set; }

        public GradeEntryForm(GradeLine line, string title)
        {
            _line = line.Clone();
            TraceUi.Setup(this, "Revisar Rasante - " + title, 720, 470);
            _grid.SetBounds(10, 10, 580, 370);
            _grid.AllowUserToAddRows = false; _grid.AllowUserToDeleteRows = false; _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; _grid.MultiSelect = false;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            foreach (var h in new[] { "PK", "Cota", "Kv", "Tangente", "Flecha", "Pendiente (%)" })
                _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, SortMode = DataGridViewColumnSortMode.NotSortable });
            for (int c = 3; c < 6; c++) _grid.Columns[c].ReadOnly = true;
            _grid.CellEndEdit += (s, e) => CellEdited(e.RowIndex, e.ColumnIndex);
            Controls.Add(_grid);
            int y = 10;
            TraceUi.Btn(this, "Insertar...", 600, y, 110, Insert); y += 34;
            TraceUi.Btn(this, "Borrar", 600, y, 110, Delete); y += 34;
            TraceUi.Btn(this, "Desplazar P.K....", 600, y, 110, ShiftPk); y += 34;
            TraceUi.Btn(this, "Desplazar cotas...", 600, y, 110, ShiftZ); y += 34;
            TraceUi.Btn(this, "Invertir", 600, y, 110, () => Apply(GradeEdit.Reverse(_line))); y += 50;
            TraceUi.Btn(this, "Guardar .RAS...", 600, y, 110, Save);
            _msg.SetBounds(10, 386, 700, 34); Controls.Add(_msg);
            var ok = TraceUi.Btn(this, "Aceptar", 510, 428, 95, () => { Result = _line; DialogResult = DialogResult.OK; Close(); });
            var cancel = TraceUi.Btn(this, "Anular", 615, 428, 95, () => { DialogResult = DialogResult.Cancel; Close(); });
            CancelButton = cancel;
            Fill();
        }

        void Fill()
        {
            _filling = true;
            _grid.Rows.Clear();
            var vs = _line.Vertices;
            for (int i = 0; i < vs.Count; i++)
            {
                var v = vs[i];
                double slope = i + 1 < vs.Count ? _line.SegmentSlope(i) * 100 : double.NaN;
                int r = _grid.Rows.Add(v.Pk.ToString("0.000", TraceUi.Inv), v.Elevation.ToString("0.000", TraceUi.Inv),
                    v.Parameter.ToString("0.000", TraceUi.Inv), v.Tangent.ToString("0.000", TraceUi.Inv), v.Sag.ToString("0.000", TraceUi.Inv),
                    double.IsNaN(slope) ? "" : slope.ToString("0.000", TraceUi.Inv) + " %");
                if (!double.IsNaN(slope)) _grid.Rows[r].Cells[5].Style.ForeColor = slope >= 0 ? Color.ForestGreen : Color.Firebrick;
                if (i == 0 || i == vs.Count - 1) _grid.Rows[r].Cells[2].ReadOnly = true;
            }
            _filling = false;
            var issues = GradeCheck.Check(_line, 0);
            _msg.ForeColor = issues.Count == 0 ? SystemColors.ControlText : Color.Firebrick;
            _msg.Text = "Elementos: " + vs.Count + "   PK " + _line.StartPk.ToString("0.000", TraceUi.Inv) + " a " + _line.EndPk.ToString("0.000", TraceUi.Inv)
                + (issues.Count == 0 ? "" : "\n" + issues.Count + " avisos: " + issues[0].Message);
        }

        void Apply(GradeLine g) { _line = g; Modified = true; Fill(); }

        int Selected { get { return _grid.CurrentRow == null ? -1 : _grid.CurrentRow.Index; } }

        void CellEdited(int row, int col)
        {
            if (_filling || row < 0) return;
            double v;
            if (!TraceUi.TryParse(Convert.ToString(_grid.Rows[row].Cells[col].Value), out v)) { _msg.Text = "Valor no válido."; Fill(); return; }
            try
            {
                if (col == 0) Apply(GradeEdit.Move(_line, row, v, null));
                else if (col == 1) Apply(GradeEdit.Move(_line, row, null, v));
                else if (col == 2) Apply(GradeEdit.SetCurve(_line, row, v > 0 ? GradeCurve.Parabolic : GradeCurve.None, GradeCurveBy.Parameter, v));
            }
            catch (ArgumentException ex) { _msg.ForeColor = Color.Firebrick; _msg.Text = ex.Message; BeginInvoke((Action)Fill); }
        }

        void Insert()
        {
            double pk, z;
            if (!TraceUi.AskNumber(this, "Insertar vértice", "P.K.:", Selected >= 0 && Selected + 1 < _line.Vertices.Count ? (_line.Vertices[Selected].Pk + _line.Vertices[Selected + 1].Pk) / 2 : _line.StartPk, out pk)) return;
            double def = GradeQuery.ElevationAt(_line, pk);
            if (!TraceUi.AskNumber(this, "Insertar vértice", "Cota:", double.IsNaN(def) ? 0 : def, out z)) return;
            try { Apply(GradeEdit.Insert(_line, pk, z)); } catch (ArgumentException ex) { _msg.Text = ex.Message; }
        }

        void Delete()
        {
            try { if (Selected >= 0) Apply(GradeEdit.Delete(_line, Selected)); } catch (ArgumentException ex) { _msg.Text = ex.Message; }
        }

        void ShiftPk()
        {
            double v;
            if (TraceUi.AskNumber(this, "Desplazar P.K.", "Nuevo P.K. inicial:", _line.StartPk, out v)) Apply(GradeEdit.ShiftPk(_line, v - _line.StartPk));
        }

        void ShiftZ()
        {
            double v;
            if (TraceUi.AskNumber(this, "Desplazar cotas", "Desplazar (m):", 0, out v)) Apply(GradeEdit.ShiftElevation(_line, v));
        }

        void Save()
        {
            using (var dlg = new SaveFileDialog { Filter = "Rasante de REF (*.ras)|*.ras", Title = "Guardar la rasante", DefaultExt = "ras", FileName = string.IsNullOrEmpty(_line.Name) ? "" : _line.Name })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { RasFile.Write(GradeRas.ToDocument(_line), dlg.FileName, true); _msg.ForeColor = SystemColors.ControlText; _msg.Text = "Rasante guardada en " + dlg.FileName + "."; }
                catch (Exception ex) when (ex is ArgumentException || ex is System.IO.IOException || ex is UnauthorizedAccessException) { _msg.Text = ex.Message; }
            }
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }
}
