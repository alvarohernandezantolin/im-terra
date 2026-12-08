using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Utilidades comunes de los cuadros de la spec 057.</summary>
    static class TraceUi
    {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string F3(double v) { return v.ToString("0.000", Inv); }
        public static string F4(double v) { return v.ToString("0.0000", Inv); }

        public static bool TryParse(string t, out double v)
        {
            return double.TryParse((t ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);
        }

        public static void Setup(Form f, string title, int w, int h)
        {
            f.Text = title;
            f.Font = new Font("Segoe UI", 9f);
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false; f.MinimizeBox = false; f.ShowIcon = false; f.ShowInTaskbar = false;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ClientSize = new Size(w, h);
        }

        public static Button Btn(Form f, string text, int x, int y, int w, Action a)
        {
            var b = new Button { Text = text, Left = x, Top = y, Width = w, Height = 28 };
            b.Click += (s, e) => a();
            f.Controls.Add(b);
            return b;
        }

        /// <summary>El grupo dibujado con el elemento elegido resaltado (blanco) y su inicio y final marcados.</summary>
        public static void PaintGroup(Graphics g, Rectangle r, IList<TraceElement> els, int selected)
        {
            g.Clear(Previews.Background);
            if (els.Count == 0) return;
            List<Tuple<string, double, double>> marks = null;
            if (selected >= 0 && selected < els.Count)
            {
                var e = els[selected];
                double ex, ey; e.EndPoint(out ex, out ey);
                marks = new List<Tuple<string, double, double>> { Tuple.Create("I", e.X, e.Y), Tuple.Create("F", ex, ey) };
            }
            var P = Previews.DrawTrace(g, r, els, null, marks);
            if (marks == null) return;
            var sel = els[selected];
            var pts = sel.Sample(Math.Max(sel.Length / 80, 1e-6)).Select(p => P(p[0], p[1])).ToArray();
            if (pts.Length >= 2)
                using (var pen = new Pen(Color.White, 4f) { LineJoin = LineJoin.Round })
                    g.DrawLines(pen, pts);
        }

        public static Bitmap Snapshot(Form f)
        {
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-4000, -4000);
            f.Show(); Application.DoEvents();
            var bmp = new Bitmap(f.Width, f.Height);
            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
            f.Hide();
            return bmp;
        }

        /// <summary>Pide un texto en un cuadro pequeño; null si se anula.</summary>
        public static string AskText(IWin32Window owner, string title, string label, string def)
        {
            using (var f = new Form())
            {
                Setup(f, title, 320, 96);
                f.Controls.Add(new Label { Text = label, Left = 10, Top = 14, Width = 70 });
                var tb = new TextBox { Left = 84, Top = 10, Width = 222, Text = def ?? "" };
                f.Controls.Add(tb);
                var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Left = 120, Top = 56, Width = 90, Height = 28 };
                var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Left = 216, Top = 56, Width = 90, Height = 28 };
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;
                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
            }
        }

        /// <summary>Pide un número en un cuadro pequeño; false si se anula.</summary>
        public static bool AskNumber(IWin32Window owner, string title, string label, double def, out double v)
        {
            v = def;
            using (var f = new Form())
            {
                Setup(f, title, 300, 96);
                f.Controls.Add(new Label { Text = label, Left = 10, Top = 14, Width = 120 });
                var tb = new TextBox { Left = 130, Top = 10, Width = 156, Text = def.ToString("0.###", Inv) };
                f.Controls.Add(tb);
                var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Left = 110, Top = 56, Width = 86, Height = 28 };
                var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Left = 200, Top = 56, Width = 86, Height = 28 };
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(owner) != DialogResult.OK) return false;
                return TryParse(tb.Text, out v);
            }
        }
    }

    /// <summary>
    /// Cuadro «Edición de Curva» (spec 057, RF-13 y D-4): clotoide (A o L), curva circular (R; L se calcula) y clotoide (A o L) de un vértice
    /// entre dos rectas, recalculado como C-C-C asimétrico. A = 0 quiere decir que no hay clotoide en ese lado.
    /// </summary>
    public class TraceCurveForm : Form
    {
        readonly TraceGroup _g;
        readonly int _arc;
        double _a1, _r, _a2;
        readonly TextBox _tA1 = new TextBox(), _tL1 = new TextBox(), _tR = new TextBox(), _tL = new TextBox(), _tA2 = new TextBox(), _tL2 = new TextBox();
        readonly Label _err = new Label();
        readonly Panel _view = new Panel();
        readonly Button _ok;
        /// <summary>El resultado (null si los datos no valen).</summary>
        public TraceEdit Result;

        public TraceCurveForm(TraceGroup g, int arcIndex)
        {
            _g = g; _arc = arcIndex;
            int l1, l2;
            TraceGroupOps.IsVertex(g, arcIndex, out l1, out l2);
            _r = Math.Abs(g.Elements[arcIndex].Radius);
            _a1 = l1 + 1 < arcIndex ? g.Elements[l1 + 1].A : 0;
            _a2 = arcIndex + 1 < l2 ? g.Elements[arcIndex + 1].A : 0;
            TraceUi.Setup(this, "Edición de Curva", 600, 340);
            int y = 12;
            y = Group("Clotoide", y, _tA1, "Parámetro", _tL1, "Longitud", false);
            y = Group("Curva Circular", y, _tR, "Radio", _tL, "Longitud", true);
            y = Group("Clotoide", y, _tA2, "Parámetro", _tL2, "Longitud", false);
            _err.SetBounds(10, y, 290, 34); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            Controls.Add(new Label { Text = "A = 0: sin clotoide en ese lado. Acepte cada valor con Intro.", Left = 312, Top = 270, Width = 276, Height = 30, ForeColor = Color.DimGray });
            _view.SetBounds(312, 12, 276, 254); _view.BackColor = Previews.Background;
            _view.Paint += (s, e) => TraceUi.PaintGroup(e.Graphics, new Rectangle(0, 0, _view.Width, _view.Height), Result != null ? Result.Elements : _g.Elements, Result != null ? Result.Source.IndexOf(_arc) : _arc);
            Controls.Add(_view);
            _ok = TraceUi.Btn(this, "Aceptar", 400, 304, 90, () => { CommitAll(); if (Result != null) { DialogResult = DialogResult.OK; Close(); } });
            var cancel = TraceUi.Btn(this, "Anular", 498, 304, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            CancelButton = cancel;
            foreach (var t in new[] { _tA1, _tL1, _tR, _tA2, _tL2 })
            {
                var tb = t;
                tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(tb); } };
                tb.Leave += (s, e) => Commit(tb);
            }
            Recalc();
        }

        int Group(string title, int y, TextBox a, string la, TextBox b, string lb, bool bReadOnly)
        {
            var g = new GroupBox { Text = title, Left = 10, Top = y, Width = 290, Height = 76 };
            g.Controls.Add(new Label { Text = la, Left = 10, Top = 23, Width = 100 });
            a.SetBounds(114, 20, 150, 23); g.Controls.Add(a);
            g.Controls.Add(new Label { Text = lb, Left = 10, Top = 49, Width = 100 });
            b.SetBounds(114, 46, 150, 23); b.ReadOnly = bReadOnly; g.Controls.Add(b);
            Controls.Add(g);
            return y + 84;
        }

        void CommitAll() { foreach (var t in new[] { _tA1, _tL1, _tR, _tA2, _tL2 }) if (t.Focused) Commit(t); }

        void Commit(TextBox t)
        {
            double v;
            if (t.ReadOnly) return;
            if (!TraceUi.TryParse(t.Text, out v) || v < 0 && t != _tR) { _err.Text = "Valor no válido."; return; }
            if (t == _tA1) _a1 = v;
            else if (t == _tA2) _a2 = v;
            else if (t == _tR) { if (Math.Abs(v) < 1e-9) { _err.Text = "El radio debe ser distinto de cero."; return; } _r = Math.Abs(v); }
            else if (t == _tL1) _a1 = v <= 0 ? 0 : Math.Sqrt(v * _r);
            else if (t == _tL2) _a2 = v <= 0 ? 0 : Math.Sqrt(v * _r);
            Recalc();
        }

        void Recalc()
        {
            try { Result = TraceGroupOps.EditVertex(_g, _arc, _a1, _r, _a2); _err.Text = ""; }
            catch (TraceException ex) { Result = null; _err.Text = ex.Message; }
            double sign = Math.Sign(_g.Elements[_arc].Radius);
            _tA1.Text = TraceUi.F3(_a1); _tL1.Text = TraceUi.F3(_a1 * _a1 / _r);
            _tA2.Text = TraceUi.F3(_a2); _tL2.Text = TraceUi.F3(_a2 * _a2 / _r);
            _tR.Text = TraceUi.F3(sign * _r);
            var arc = Result == null ? null : Result.Elements.FirstOrDefault(e => e.Kind == TraceKind.Arc);
            _tL.Text = arc == null ? "" : TraceUi.F3(arc.Length);
            if (_ok != null) _ok.Enabled = Result != null;
            _view.Invalidate();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>
    /// Cuadro «Alineaciones» (spec 057, RF-13): la lista de la agrupación con Tipo, P.K., X, Y, Azimut, Longitud, Radio, Parámetro y Radio
    /// Final (más la fila del final), *Editar…*, *Detalles…*, *Borrar…*, *P.K…* e *Invertir*, y la vista previa del grupo (P-3). Los cambios se
    /// acumulan en una copia y se aplican al pulsar *Aceptar*.
    /// </summary>
    public class TraceGroupForm : Form
    {
        TraceGroup _work;
        List<int> _src;
        readonly ListView _list = new ListView();
        readonly Panel _view = new Panel();
        readonly Label _msg = new Label();
        /// <summary>El resultado al aceptar (null si no hay cambios o se anula).</summary>
        public TraceEdit Result;
        bool _changed;

        public TraceGroupForm(TraceGroup g, int selected)
        {
            _work = g.Clone();
            _src = Enumerable.Range(0, g.Count).ToList();
            TraceUi.Setup(this, "Alineaciones", 960, 470);
            _list.SetBounds(10, 10, 640, 380);
            _list.View = View.Details; _list.FullRowSelect = true; _list.HideSelection = false; _list.MultiSelect = false;
            _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            foreach (var c in new[] { "Tipo", "P.K.", "Coor. X", "Coor. Y", "Azimut", "Longitud", "Radio", "Parámetro", "Radio Final" })
                _list.Columns.Add(c, c == "Tipo" ? 60 : c.StartsWith("Coor") ? 84 : c == "Radio Final" ? 74 : c == "Parámetro" ? 72 : 60, c == "Tipo" ? HorizontalAlignment.Left : HorizontalAlignment.Right);
            _list.SelectedIndexChanged += (s, e) => _view.Invalidate();
            _list.DoubleClick += (s, e) => EditSelected();
            Controls.Add(_list);
            _view.SetBounds(660, 10, 290, 380); _view.BackColor = Previews.Background;
            _view.Paint += (s, e) => TraceUi.PaintGroup(e.Graphics, new Rectangle(0, 0, _view.Width, _view.Height), _work.Elements, Selected);
            Controls.Add(_view);
            _msg.SetBounds(10, 396, 940, 20); _msg.ForeColor = Color.Firebrick; Controls.Add(_msg);
            int y = 428;
            TraceUi.Btn(this, "Editar...", 10, y, 90, EditSelected);
            TraceUi.Btn(this, "Detalles...", 106, y, 90, Details);
            TraceUi.Btn(this, "Borrar...", 202, y, 90, RemoveSelected);
            TraceUi.Btn(this, "P.K...", 298, y, 90, SetPk);
            TraceUi.Btn(this, "Invertir", 394, y, 90, Invert);
            TraceUi.Btn(this, "Aceptar", 762, y, 90, () => { if (_changed) Result = MakeResult(); DialogResult = DialogResult.OK; Close(); });
            var cancel = TraceUi.Btn(this, "Anular", 860, y, 90, () => { Result = null; DialogResult = DialogResult.Cancel; Close(); });
            CancelButton = cancel;
            Fill(selected);
        }

        int Selected { get { return _list.SelectedIndices.Count == 0 ? -1 : Math.Min(_list.SelectedIndices[0], _work.Count - 1); } }

        TraceEdit MakeResult()
        {
            var ed = new TraceEdit();
            for (int i = 0; i < _work.Count; i++) ed.Add(_work.Elements[i], _src[i]);
            return ed;
        }

        void Fill(int sel)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var e in _work.Elements)
            {
                string tipo = e.Kind == TraceKind.Line ? "Recta" : e.Kind == TraceKind.Arc ? "Curva" : "Clotoide";
                string r = e.Kind == TraceKind.Line ? "" : TraceUi.F3(e.Kind == TraceKind.Arc ? e.Radius : e.Re);
                _list.Items.Add(new ListViewItem(new[] { tipo, TraceUi.F3(e.Pk), TraceUi.F3(e.X), TraceUi.F3(e.Y), TraceUi.F4(e.Azimuth), TraceUi.F3(e.Length), r,
                    e.Kind == TraceKind.Clothoid ? TraceUi.F3(e.A) : "", e.Kind == TraceKind.Clothoid ? TraceUi.F3(e.Rs) : "" }));
            }
            if (_work.Count > 0)
            {
                var l = _work.Elements[_work.Count - 1];
                double x, y; l.EndPoint(out x, out y);
                _list.Items.Add(new ListViewItem(new[] { "Final", TraceUi.F3(l.EndPk), TraceUi.F3(x), TraceUi.F3(y), TraceUi.F4(l.EndAzimuth), "", "", "", "" }));
            }
            _list.EndUpdate();
            if (sel >= 0 && sel < _list.Items.Count) { _list.Items[sel].Selected = true; _list.EnsureVisible(sel); }
            _view.Invalidate();
        }

        void Take(TraceEdit ed, int sel)
        {
            var src = new List<int>();
            foreach (int s in ed.Source) src.Add(s >= 0 ? _src[s] : -1);
            _work = new TraceGroup(ed.Elements);
            _src = src;
            _changed = true;
            _msg.Text = "";
            Fill(sel);
        }

        void EditSelected()
        {
            int i = Selected;
            if (i < 0) { _msg.Text = "Elija un elemento de la lista."; return; }
            try
            {
                int l1, l2;
                if (TraceGroupOps.IsVertex(_work, i, out l1, out l2))
                {
                    using (var f = new TraceCurveForm(_work, i))
                        if (f.ShowDialog(this) == DialogResult.OK && f.Result != null) Take(f.Result, f.Result.Source.IndexOf(i));
                    return;
                }
                while (i >= 0 && i < _work.Count)
                {
                    var e = _work.Elements[i];
                    var st = new TraceFormState { Kind = e.Kind, X = e.X, Y = e.Y, Azimuth = e.Azimuth, Length = e.Length, Radius = e.Radius, Re = e.Re, Rs = e.Rs, A = e.A };
                    TraceFormAction act;
                    using (var f = new TraceElementForm(st, true, i > 0))
                    {
                        f.ShowDialog(this);
                        act = f.Action; st = f.State;
                    }
                    if (act == TraceFormAction.Cancel) return;
                    var ne = st.Build(); ne.Pk = e.Pk;
                    Take(TraceGroupOps.EditElement(_work, i, ne), i);
                    if (act == TraceFormAction.Ok) return;
                    i += act == TraceFormAction.Next ? 1 : -1;
                    if (i < 0 || i >= _work.Count) return;
                    _list.Items[i].Selected = true;
                    if (TraceGroupOps.IsVertex(_work, i, out l1, out l2)) { EditSelected(); return; }
                }
            }
            catch (TraceException ex) { _msg.Text = ex.Message; }
        }

        void Details()
        {
            int i = Selected;
            if (i < 0) return;
            using (var f = new TraceDetailsForm(_work.Elements[i])) f.ShowDialog(this);
        }

        void RemoveSelected()
        {
            int i = Selected;
            if (i < 0) return;
            if (MessageBox.Show(this, "¿Borrar el elemento " + (i + 1) + " de la agrupación? Los siguientes se desplazan hasta el final del anterior.", "Borrar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { Take(TraceGroupOps.Remove(_work, i), Math.Min(i, _work.Count - 2)); }
            catch (TraceException ex) { _msg.Text = ex.Message; }
        }

        void SetPk()
        {
            int i = Math.Max(0, Selected);
            double pk;
            if (!TraceUi.AskNumber(this, "P.K.", "P.K. del elemento " + (i + 1), _work.Elements[i].Pk, out pk)) return;
            var g = _work.Clone();
            TraceGroupOps.SetPk(g, i, pk);
            var ed = new TraceEdit();
            for (int k = 0; k < g.Count; k++) ed.Add(g.Elements[k], k);
            Take(ed, i);
        }

        void Invert()
        {
            var r = _work.Reversed();
            var ed = new TraceEdit();
            for (int k = 0; k < r.Count; k++) ed.Add(r.Elements[k], _work.Count - 1 - k);
            int sel = Selected;
            Take(ed, sel < 0 ? 0 : _work.Count - 1 - sel);
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Cuadro «Convertir a Eje» (spec 057, RF-19; <c>conv_alin</c> de el programa de referencia sin *Acotar Eje*).</summary>
    public class TraceAxisForm : Form
    {
        readonly TextBox _name = new TextBox(), _pk = new TextBox(), _len = new TextBox(), _speed = new TextBox(), _cat = new TextBox();
        readonly CheckBox _export = new CheckBox { Text = "Exportar a fichero", AutoSize = true };
        readonly CheckBox _dim = new CheckBox { Text = "Acotar Eje", AutoSize = true };
        readonly Label _err = new Label();
        public string AxisName; public double StartPk, Speed; public string Category; public bool Export;
        /// <summary>☑ <i>Acotar Eje</i> (spec 061, RF-7): acota el eje al crearlo con lo guardado en la acotación.</summary>
        public bool Dimension;

        public TraceAxisForm(string name, double pk, double length, double speed, string category, bool export, string title = "Convertir a Eje", bool dimension = false)
        {
            TraceUi.Setup(this, title, 340, 290);
            int y = 14;
            Row("Nombre", _name, ref y); Row("P.K.", _pk, ref y); Row("Longitud", _len, ref y);
            var g = new GroupBox { Text = "Instrucción", Left = 10, Top = y, Width = 320, Height = 80 };
            g.Controls.Add(new Label { Text = "Velocidad", Left = 10, Top = 23, Width = 90 }); _speed.SetBounds(110, 20, 190, 23); g.Controls.Add(_speed);
            g.Controls.Add(new Label { Text = "Categoría", Left = 10, Top = 50, Width = 90 }); _cat.SetBounds(110, 47, 190, 23); g.Controls.Add(_cat);
            Controls.Add(g); y += 88;
            _export.Left = 12; _export.Top = y; Controls.Add(_export); y += 24;
            _dim.Left = 12; _dim.Top = y; _dim.Checked = dimension; Controls.Add(_dim); y += 24;
            _err.SetBounds(10, y, 320, 20); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            _name.Text = name; _pk.Text = pk.ToString("0.###", TraceUi.Inv); _len.Text = TraceUi.F3(length); _len.ReadOnly = true;
            _speed.Text = speed.ToString("0.###", TraceUi.Inv); _cat.Text = category; _export.Checked = export;
            var ok = TraceUi.Btn(this, "Aceptar", 144, 252, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 240, 252, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        void Row(string label, TextBox t, ref int y)
        {
            Controls.Add(new Label { Text = label, Left = 12, Top = y + 3, Width = 100 });
            t.SetBounds(120, y, 210, 23); Controls.Add(t);
            y += 30;
        }

        void Accept()
        {
            if (string.IsNullOrWhiteSpace(_name.Text)) { _err.Text = "Escriba el nombre del eje."; return; }
            if (!TraceUi.TryParse(_pk.Text, out StartPk)) { _err.Text = "P.K. no válido."; return; }
            if (!TraceUi.TryParse(_speed.Text, out Speed) || Speed < 0) { _err.Text = "Velocidad no válida."; return; }
            AxisName = _name.Text.Trim(); Category = _cat.Text.Trim(); Export = _export.Checked; Dimension = _dim.Checked;
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>
    /// Informe de continuidad al convertir a eje (spec 057, RF-19; cuadros <c>comptan</c>/<c>compdis</c> de el programa de referencia): una fila por unión que no
    /// cumple, *Dibujar* (marca en ERROR_EJE) y la pregunta de si se continúa.
    /// </summary>
    public class TraceJointsForm : Form
    {
        public bool Continue, DrawMarks;

        public TraceJointsForm(IList<TraceJoint> joints, string question)
        {
            TraceUi.Setup(this, "Continuidad de los elementos", 700, 330);
            var list = new ListView { View = View.Details, FullRowSelect = true, Left = 10, Top = 10, Width = 680, Height = 230, HeaderStyle = ColumnHeaderStyle.Nonclickable };
            foreach (var c in new[] { "Unión", "P.K.", "Az. entrada", "Az. salida", "Diferencia", "X", "Y", "Distancia" }) list.Columns.Add(c, 82, HorizontalAlignment.Right);
            foreach (var j in joints)
                list.Items.Add(new ListViewItem(new[] { j.Index + "-" + (j.Index + 1), TraceUi.F3(j.Pk), TraceUi.F4(j.AzIn), TraceUi.F4(j.AzOut), TraceUi.F4(AxisMath.DiffGon(j.AzOut, j.AzIn)),
                    TraceUi.F3(j.X), TraceUi.F3(j.Y), TraceUi.F3(j.Gap) }));
            Controls.Add(list);
            Controls.Add(new Label { Text = question, Left = 10, Top = 248, Width = 680, Height = 36 });
            TraceUi.Btn(this, "Dibujar", 10, 292, 90, () => { DrawMarks = true; });
            TraceUi.Btn(this, "Sí", 504, 292, 90, () => { Continue = true; DialogResult = DialogResult.OK; Close(); });
            var no = TraceUi.Btn(this, "No", 600, 292, 90, () => { Continue = false; DialogResult = DialogResult.Cancel; Close(); });
            CancelButton = no;
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }
}
