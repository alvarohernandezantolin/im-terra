using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Qué hacer al cerrar «PKs del eje»: aceptar, anular o designar un PK sobre el dibujo.</summary>
    public enum AxisPkListAction { Ok, Cancel, Pick }

    /// <summary>Cuadro «Marcas de Acotacion» (spec 061, §77.1): longitud, prolongación y lado del texto; los puntos singulares añaden Interior/Exterior/Ignorar.</summary>
    public class AxisDimMarkForm : Form
    {
        readonly TextBox _len = new TextBox(), _prol = new TextBox();
        readonly RadioButton[] _text = new RadioButton[4];
        readonly RadioButton[] _side = new RadioButton[3];
        readonly Label _err = new Label();
        public double Length, Prolongation; public DimTextMode Mode; public DimCurveSide Side;

        public AxisDimMarkForm(DimMarkOptions m, DimCurveSide side, bool singular)
        {
            TraceUi.Setup(this, "Marcas de Acotación", 300, singular ? 250 : 230);
            var g = new GroupBox { Text = "Marcas", Left = 10, Top = 8, Width = 280, Height = 72 };
            g.Controls.Add(new Label { Text = "Longitud Marca", Left = 10, Top = 20, Width = 120 }); _len.SetBounds(160, 17, 100, 23); g.Controls.Add(_len);
            g.Controls.Add(new Label { Text = "Longitud Prolongación", Left = 10, Top = 46, Width = 140 }); _prol.SetBounds(160, 43, 100, 23); g.Controls.Add(_prol);
            Controls.Add(g);
            var t = new GroupBox { Text = "Textos", Left = 10, Top = 86, Width = 280, Height = singular ? 92 : 100 };
            string[] names = { "Sin texto", "Izquierda", "Centro", "Derecha" };
            var pText = singular ? new Panel { Left = 10, Top = 16, Width = 170, Height = 56 } : new Panel { Left = 10, Top = 16, Width = 260, Height = 80 };
            t.Controls.Add(pText);
            Panel pSide = null;
            for (int i = 0; i < 4; i++)
            {
                _text[i] = new RadioButton { Text = names[i], AutoSize = true, Left = 0, Top = 2 + 19 * i };
                if (singular) { _text[i].Left = i < 2 ? 0 : 90; _text[i].Top = 4 + 22 * (i % 2); }
                pText.Controls.Add(_text[i]);
            }
            if (singular)
            {
                string[] sn = { "Interior", "Exterior", "Ignorar" };
                pSide = new Panel { Left = 185, Top = 16, Width = 90, Height = 70 }; t.Controls.Add(pSide);
                for (int i = 0; i < 3; i++) { _side[i] = new RadioButton { Text = sn[i], AutoSize = true, Left = 0, Top = 2 + 22 * i }; pSide.Controls.Add(_side[i]); }
                _side[(int)side].Checked = true;
            }
            Controls.Add(t);
            _len.Text = m.Length.ToString("0.###", TraceUi.Inv); _prol.Text = m.Prolongation.ToString("0.###", TraceUi.Inv);
            _text[(int)m.Text].Checked = true;
            int y = singular ? 184 : 192;
            _err.SetBounds(10, y - 4, 280, 16); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            var ok = TraceUi.Btn(this, "Aceptar", 12, y + 14, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 108, y + 14, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        void Accept()
        {
            if (!TraceUi.TryParse(_len.Text, out Length) || Length < 0 || !TraceUi.TryParse(_prol.Text, out Prolongation) || Prolongation < 0) { _err.Text = "Valor no válido."; return; }
            Mode = DimTextMode.None;
            for (int i = 0; i < 4; i++) if (_text[i].Checked) Mode = (DimTextMode)i;
            Side = DimCurveSide.Interior;
            for (int i = 0; i < 3; i++) if (_side[i] != null && _side[i].Checked) Side = (DimCurveSide)i;
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Cuadro «PKs del eje» (spec 061, D-5): lista de distancias con <i>Designar &lt;</i>, <i>Cambiar</i>, <i>Borrar</i>, <i>Leer</i>, <i>Grabar</i> y <i>Limpiar</i>.</summary>
    public class AxisPkListForm : Form
    {
        readonly ListBox _list = new ListBox();
        readonly TextBox _value = new TextBox();
        readonly Label _err = new Label();
        readonly Button _change, _delete, _save, _clear;
        public List<double> Pks = new List<double>();
        public AxisPkListAction Action = AxisPkListAction.Cancel;

        public AxisPkListForm(IEnumerable<double> pks)
        {
            TraceUi.Setup(this, "PKs del eje", 330, 330);
            Pks = new List<double>(pks);
            Controls.Add(new Label { Text = "Distancias", Left = 150, Top = 10, Width = 100 });
            _list.SetBounds(150, 30, 165, 240); _list.SelectedIndexChanged += (s, e) => Sync(); Controls.Add(_list);
            TraceUi.Btn(this, "Designar <", 12, 28, 125, () => { Action = AxisPkListAction.Pick; DialogResult = DialogResult.OK; Close(); });
            _change = TraceUi.Btn(this, "Cambiar", 12, 62, 125, Change);
            _delete = TraceUi.Btn(this, "Borrar", 12, 96, 125, Delete);
            TraceUi.Btn(this, "Leer", 12, 130, 125, Read);
            _save = TraceUi.Btn(this, "Grabar", 12, 164, 125, Save);
            _clear = TraceUi.Btn(this, "Limpiar", 12, 198, 125, () => { Pks.Clear(); Refill(); });
            Controls.Add(new Label { Text = "Distancia (mtrs)", Left = 12, Top = 236, Width = 125 });
            _value.SetBounds(12, 254, 125, 23); _value.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Add(); } };
            Controls.Add(_value);
            _err.SetBounds(150, 274, 170, 16); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            var ok = TraceUi.Btn(this, "Aceptar", 12, 294, 90, () => { Action = AxisPkListAction.Ok; DialogResult = DialogResult.OK; Close(); });
            var cancel = TraceUi.Btn(this, "Anular", 108, 294, 90, () => { Action = AxisPkListAction.Cancel; DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = null; CancelButton = cancel;
            Refill();
        }

        void Refill()
        {
            _list.Items.Clear();
            foreach (double p in Pks) _list.Items.Add(p.ToString("0.000", TraceUi.Inv));
            Sync();
        }

        void Sync()
        {
            bool sel = _list.SelectedIndex >= 0;
            _change.Enabled = sel; _delete.Enabled = sel; _save.Enabled = Pks.Count > 0; _clear.Enabled = Pks.Count > 0;
            if (sel) _value.Text = Pks[_list.SelectedIndex].ToString("0.###", TraceUi.Inv);
        }

        bool Parse(out double v)
        {
            if (TraceUi.TryParse(_value.Text, out v)) { _err.Text = ""; return true; }
            _err.Text = "Distancia no válida."; return false;
        }

        void Add() { double v; if (!Parse(out v)) return; Pks.Add(v); Refill(); _value.Clear(); _value.Focus(); }
        void Change() { double v; if (_list.SelectedIndex < 0 || !Parse(out v)) return; Pks[_list.SelectedIndex] = v; Refill(); }
        void Delete() { if (_list.SelectedIndex < 0) return; Pks.RemoveAt(_list.SelectedIndex); Refill(); }

        /// <summary>Añade un PK designado en el dibujo (lo usa el comando tras <i>Designar &lt;</i>).</summary>
        public void AddPicked(double pk) { Pks.Add(pk); Refill(); }

        void Read()
        {
            using (var dlg = new OpenFileDialog { Filter = "Texto (*.txt)|*.txt|Todos|*.*", Title = "Leer los PK" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { Pks.AddRange(AxisDimSettings.ParsePks(string.Join(";", File.ReadAllLines(dlg.FileName)))); Refill(); }
                catch (IOException ex) { _err.Text = ex.Message; }
            }
        }

        void Save()
        {
            using (var dlg = new SaveFileDialog { Filter = "Texto (*.txt)|*.txt", Title = "Grabar los PK", DefaultExt = "txt" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllLines(dlg.FileName, Pks.Select(p => p.ToString("0.###", TraceUi.Inv))); }
                catch (IOException ex) { _err.Text = ex.Message; }
            }
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Qué hizo el usuario en el cuadro «Acotación de ejes».</summary>
    public enum AxisDimAction { Cancel, Ok }

    /// <summary>
    /// Cuadro «Acotacion de Ejes» de el programa de referencia (spec 061, RF-6; §77.1) con vista previa de las marcas (RNF-3): intervalos con sus <i>Opciones…</i>, puntos
    /// singulares, puntos de intersección, invertir, PKs específicos, escala, altura de texto, capa, estilo y nombre del eje.
    /// </summary>
    public class AxisDimForm : Form
    {
        readonly TextBox _short = new TextBox(), _long = new TextBox(), _height = new TextBox(), _layer = new TextBox();
        readonly ComboBox _scale = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown }, _style = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly CheckBox _sing = new CheckBox { Text = "Puntos Singulares", AutoSize = true }, _pi = new CheckBox { Text = "Puntos de Intersección", AutoSize = true },
            _inv = new CheckBox { Text = "Invertir Verticalmente", AutoSize = true }, _spec = new CheckBox { Text = "PKs Específicos", AutoSize = true },
            _name = new CheckBox { Text = "Rotular nombre del Eje", AutoSize = true };
        readonly Button _pks;
        readonly Label _err = new Label();
        readonly PictureBox _preview = new PictureBox { BorderStyle = BorderStyle.FixedSingle };
        readonly AxisDimOptions _o;
        readonly PlanAxis _demo;
        bool _loading;
        public AxisDimOptions Options { get { return _o; } }
        public AxisDimAction Action = AxisDimAction.Cancel;
        /// <summary>Lo llama <i>Pks…</i> para abrir «PKs del eje» (la hace el comando, que puede designar PK en el dibujo).</summary>
        public Func<List<double>, List<double>> EditPks;

        static readonly string[] Scales = { "50", "100", "200", "250", "400", "500", "1000", "2000", "3000", "5000", "10000", "20000", "50000" };

        public AxisDimForm(AxisDimOptions o, IEnumerable<string> styles, bool single)
        {
            _o = o.Clone();
            TraceUi.Setup(this, "Acotación de ejes", 560, 360);
            var g = new GroupBox { Text = "Acotación", Left = 10, Top = 6, Width = 330, Height = 188 };
            g.Controls.Add(new Label { Text = "Intervalo Marcas Cortas", Left = 10, Top = 24, Width = 140 }); _short.SetBounds(150, 21, 70, 23); g.Controls.Add(_short);
            Opt(g, 228, 20, () => EditMark(_o.Short, false));
            g.Controls.Add(new Label { Text = "Intervalo Marcas Largas", Left = 10, Top = 52, Width = 140 }); _long.SetBounds(150, 49, 70, 23); g.Controls.Add(_long);
            Opt(g, 228, 48, () => EditMark(_o.Long, false));
            _sing.Left = 10; _sing.Top = 82; g.Controls.Add(_sing); Opt(g, 228, 76, () => EditMark(_o.Singular, true));
            _pi.Left = 10; _pi.Top = 108; g.Controls.Add(_pi);
            _inv.Left = 10; _inv.Top = 132; g.Controls.Add(_inv);
            _spec.Left = 10; _spec.Top = 156; g.Controls.Add(_spec);
            _pks = new Button { Text = "Pks...", Left = 228, Top = 152, Width = 90, Height = 26 }; _pks.Click += (s, e) => EditPkList(); g.Controls.Add(_pks);
            Controls.Add(g);
            Controls.Add(new Label { Text = "Escala", Left = 12, Top = 206, Width = 50 }); _scale.SetBounds(66, 203, 80, 23); _scale.Items.AddRange(Scales); Controls.Add(_scale);
            Controls.Add(new Label { Text = "Alt. Texto", Left = 160, Top = 206, Width = 66 }); _height.SetBounds(228, 203, 70, 23); Controls.Add(_height);
            Controls.Add(new Label { Text = "Capa", Left = 12, Top = 236, Width = 50 }); _layer.SetBounds(66, 233, 232, 23); Controls.Add(_layer);
            Controls.Add(new Label { Text = "Estilo", Left = 12, Top = 266, Width = 50 }); _style.SetBounds(66, 263, 232, 23); Controls.Add(_style);
            _name.Left = 12; _name.Top = 296; Controls.Add(_name);
            _err.SetBounds(10, 318, 330, 18); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            _preview.SetBounds(350, 12, 200, 296); _preview.Paint += PaintPreview; Controls.Add(_preview);
            foreach (var s in styles) _style.Items.Add(s);
            if (_style.Items.Count == 0) _style.Items.Add(_o.Style);
            _demo = new PlanAxis { Name = "Eje" };
            _demo.Elements.Add(AxisElement.NewLine(0, 0, 0, 100, 160));
            _demo.Elements.Add(AxisElement.NewArc(160, 160, 0, 100, 130, 90));
            Load();
            var ok = TraceUi.Btn(this, "Aceptar", 350, 322, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 446, 322, 90, () => { Action = AxisDimAction.Cancel; DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
            _spec.Enabled = single; _pks.Enabled = single && _o.UseSpecific;
            _spec.CheckedChanged += (s, e) => { _pks.Enabled = single && _spec.Checked; };
            _scale.SelectedIndexChanged += (s, e) => ScaleChanged();
            _scale.Leave += (s, e) => ScaleChanged();
            foreach (var c in new Control[] { _short, _long, _height }) c.TextChanged += (s, e) => Preview();
            foreach (var c in new[] { _sing, _pi, _inv, _name }) c.CheckedChanged += (s, e) => Preview();
        }

        void Opt(GroupBox g, int x, int y, Action a) { var b = new Button { Text = "Opciones...", Left = x, Top = y, Width = 90, Height = 26 }; b.Click += (s, e) => a(); g.Controls.Add(b); }

        void Load()
        {
            _loading = true;
            _short.Text = _o.Short.Interval.ToString("0.###", TraceUi.Inv); _long.Text = _o.Long.Interval.ToString("0.###", TraceUi.Inv);
            _sing.Checked = _o.SingularOn; _pi.Checked = _o.Intersections; _inv.Checked = _o.InvertVertically; _spec.Checked = _o.UseSpecific; _name.Checked = _o.AxisName;
            _scale.Text = _o.Scale.ToString("0.###", TraceUi.Inv); _height.Text = _o.TextHeight.ToString("0.###", TraceUi.Inv);
            _layer.Text = _o.Layer;
            int ix = _style.Items.IndexOf(_o.Style); if (ix < 0) { _style.Items.Add(_o.Style); ix = _style.Items.Count - 1; }
            _style.SelectedIndex = ix;
            _loading = false; Preview();
        }

        /// <summary>Al cambiar la escala, la altura de texto cambia en proporción (a 1:1000, 1,5; a 1:500, 0,75; §77.1).</summary>
        void ScaleChanged()
        {
            if (_loading) return;
            double s;
            if (!TraceUi.TryParse(_scale.Text, out s) || s <= 0) return;
            _height.Text = (1.5 * s / 1000.0).ToString("0.###", TraceUi.Inv);
            Preview();
        }

        void EditMark(DimMarkOptions m, bool singular)
        {
            using (var f = new AxisDimMarkForm(m, _o.CurveSide, singular))
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    m.Length = f.Length; m.Prolongation = f.Prolongation; m.Text = f.Mode;
                    if (singular) _o.CurveSide = f.Side;
                    Preview();
                }
        }

        void EditPkList()
        {
            if (EditPks == null) return;
            var r = EditPks(_o.SpecificPks);
            if (r != null) { _o.SpecificPks = r; }
        }

        bool Read()
        {
            double a, b, h, s;
            if (!TraceUi.TryParse(_short.Text, out a) || a < 0 || !TraceUi.TryParse(_long.Text, out b) || b < 0) { _err.Text = "Intervalo no válido."; return false; }
            if (!TraceUi.TryParse(_height.Text, out h) || h <= 0) { _err.Text = "Altura de texto no válida."; return false; }
            if (!TraceUi.TryParse(_scale.Text, out s) || s <= 0) { _err.Text = "Escala no válida."; return false; }
            if (string.IsNullOrWhiteSpace(_layer.Text)) { _err.Text = "Escriba la capa."; return false; }
            _o.Short.Interval = a; _o.Long.Interval = b; _o.TextHeight = h; _o.Scale = s; _o.Layer = _layer.Text.Trim();
            _o.SingularOn = _sing.Checked; _o.Intersections = _pi.Checked; _o.InvertVertically = _inv.Checked; _o.UseSpecific = _spec.Checked && _spec.Enabled; _o.AxisName = _name.Checked;
            _o.Style = _style.SelectedItem as string ?? _o.Style;
            _err.Text = "";
            return true;
        }

        void Accept() { if (!Read()) return; Action = AxisDimAction.Ok; DialogResult = DialogResult.OK; Close(); }

        void Preview() { if (_loading) return; Read(); _preview.Invalidate(); }

        void PaintPreview(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Color.Black); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            DimResult r;
            var o = _o.Clone(); o.UseSpecific = false; o.AxisName = false;
            try { r = AxisDimensioning.Build(_demo, o); } catch (Exception) { return; }
            // ajusta el eje de ejemplo (en metros) a la caja y pinta el eje y las marcas; los textos, como trazos grises
            double minx = double.MaxValue, miny = double.MaxValue, maxx = double.MinValue, maxy = double.MinValue;
            Action<double, double> grow = (x, y) => { minx = Math.Min(minx, x); maxx = Math.Max(maxx, x); miny = Math.Min(miny, y); maxy = Math.Max(maxy, y); };
            var axisPts = new List<PointF>();
            for (double pk = 0; pk <= _demo.EndPk; pk += 2) { var p = AxisQuery.PointAt(_demo, pk); axisPts.Add(new PointF((float)p.X, (float)p.Y)); grow(p.X, p.Y); }
            foreach (var l in r.Lines) { grow(l.X1, l.Y1); grow(l.X2, l.Y2); }
            double w = Math.Max(maxx - minx, 1), h = Math.Max(maxy - miny, 1);
            double sc = Math.Min((_preview.Width - 16) / w, (_preview.Height - 16) / h);
            Func<double, double, PointF> P = (x, y) => new PointF((float)(8 + (x - minx) * sc), (float)(_preview.Height - 8 - (y - miny) * sc));
            using (var pen = new Pen(Color.White, 2f)) g.DrawLines(pen, axisPts.Select(p => P(p.X, p.Y)).ToArray());
            using (var pen = new Pen(Color.Gold, 1f))
                foreach (var l in r.Lines) g.DrawLine(l.LineType != null ? Pens.Cyan : pen, P(l.X1, l.Y1), P(l.X2, l.Y2));
            using (var pen = new Pen(Color.Gray, 1f))
                foreach (var t in r.Texts)
                {
                    double len = Math.Max(t.Text.Trim().Length * 0.6 * t.Height, t.Height);
                    double dx = Math.Cos(t.Rotation), dy = Math.Sin(t.Rotation);
                    double a0 = t.HAlign == 2 ? -len : t.HAlign == 1 || t.HAlign == 4 ? -len / 2 : 0;
                    g.DrawLine(pen, P(t.X + dx * a0, t.Y + dy * a0), P(t.X + dx * (a0 + len), t.Y + dy * (a0 + len)));
                }
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Cuadro «Rotular de Alineaciones» (spec 061, §77.3): lista de estilos (REF y MOP Chile).</summary>
    public class AxisTableStyleForm : Form
    {
        readonly ListBox _list = new ListBox();
        public bool MopChile { get { return _list.SelectedIndex == 1; } }

        public AxisTableStyleForm()
        {
            TraceUi.Setup(this, "Rotular de Alineaciones", 260, 190);
            var g = new GroupBox { Text = "Estilo", Left = 10, Top = 8, Width = 240, Height = 100 };
            _list.SetBounds(10, 20, 220, 70); _list.Items.AddRange(new object[] { RefProgram.Code, "MOP Chile" }); _list.SelectedIndex = 0; g.Controls.Add(_list);
            Controls.Add(g);
            var ok = TraceUi.Btn(this, "Aceptar", 12, 148, 90, () => { DialogResult = DialogResult.OK; Close(); });
            var cancel = TraceUi.Btn(this, "Anular", 108, 148, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Cuadro «Dibujo de Diagrama de Curvatura» (spec 061, §77.4): PK inicial y final, factor de curvatura y altura de los textos.</summary>
    public class AxisCurvatureForm : Form
    {
        readonly TextBox _a = new TextBox(), _b = new TextBox(), _f = new TextBox(), _h = new TextBox();
        readonly Label _err = new Label();
        public double PkStart, PkEnd, Factor, TextHeight;

        public AxisCurvatureForm(double pkStart, double pkEnd, double factor, double textHeight)
        {
            TraceUi.Setup(this, "Dibujo de Diagrama de Curvatura", 300, 220);
            var g = new GroupBox { Text = "PKs", Left = 10, Top = 8, Width = 280, Height = 74 };
            g.Controls.Add(new Label { Text = "PK Inicial", Left = 10, Top = 22, Width = 90 }); _a.SetBounds(150, 19, 110, 23); g.Controls.Add(_a);
            g.Controls.Add(new Label { Text = "PK Final", Left = 10, Top = 48, Width = 90 }); _b.SetBounds(150, 45, 110, 23); g.Controls.Add(_b);
            Controls.Add(g);
            Controls.Add(new Label { Text = "Factor Curvatura (K/R)", Left = 12, Top = 95, Width = 140 }); _f.SetBounds(160, 92, 110, 23); Controls.Add(_f);
            Controls.Add(new Label { Text = "Altura Textos", Left = 12, Top = 123, Width = 140 }); _h.SetBounds(160, 120, 110, 23); Controls.Add(_h);
            _err.SetBounds(10, 150, 280, 16); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            _a.Text = TraceUi.F3(pkStart); _b.Text = TraceUi.F3(pkEnd); _f.Text = factor.ToString("0.###", TraceUi.Inv); _h.Text = textHeight.ToString("0.###", TraceUi.Inv);
            var ok = TraceUi.Btn(this, "Aceptar", 12, 176, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 108, 176, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        void Accept()
        {
            if (!TraceUi.TryParse(_a.Text, out PkStart) || !TraceUi.TryParse(_b.Text, out PkEnd)) { _err.Text = "PK no válido."; return; }
            if (!(PkEnd > PkStart)) { _err.Text = "El PK final debe ser mayor que el inicial."; return; }
            if (!TraceUi.TryParse(_f.Text, out Factor) || Factor == 0) { _err.Text = "Factor no válido."; return; }
            if (!TraceUi.TryParse(_h.Text, out TextHeight) || TextHeight <= 0) { _err.Text = "Altura no válida."; return; }
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }
}
