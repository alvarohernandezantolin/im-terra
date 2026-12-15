using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Ventana «Definición de Guitarras» (spec 035, RF-7; Funciones_probadas §41.3): a la izquierda los elementos disponibles, a la derecha la composición
    /// (de arriba abajo, como en el programa de referencia), con los botones <c>&gt;</c> <c>&lt;</c> Arriba Abajo y Borrar todo, los datos del elemento elegido (título, decimales, 2.º,
    /// texto y si está activo), el nombre, las escalas y las opciones, y Abrir / Importar .GTR / Plantilla / Guardar. La lógica es la de <see cref="GuitarEdit"/>.
    /// </summary>
    public class GuitarEditorForm : Form
    {
        readonly ListBox _avail = new ListBox { IntegralHeight = false }, _comp = new ListBox { IntegralHeight = false };
        readonly TextBox _name = new TextBox(), _title = new TextBox(), _text = new TextBox(), _hs = new TextBox(), _vs = new TextBox(), _cs = new TextBox();
        readonly NumericUpDown _dec = new NumericUpDown { Minimum = 0, Maximum = 6 };
        readonly CheckBox _second = new CheckBox { Text = "2.º terreno / 2.ª rasante", AutoSize = true }, _enabled = new CheckBox { Text = "Activo", AutoSize = true };
        readonly CheckBox _singular = new CheckBox { Text = "Puntos singulares", AutoSize = true }, _curves = new CheckBox { Text = "Acuerdos verticales", AutoSize = true }, _frame = new CheckBox { Text = "Rotular marco", AutoSize = true };
        readonly Label _msg = new Label { AutoSize = false, Height = 38, Dock = DockStyle.Bottom, ForeColor = Color.DimGray };
        GuitarDefinition _g;
        bool _loading;

        /// <summary>Ruta del último fichero guardado desde la ventana (null si no se ha guardado).</summary>
        public string SavedPath { get; private set; }

        /// <summary>La guitarra tal como queda al aceptar.</summary>
        public GuitarDefinition Result { get { Pull(); return _g; } }

        public GuitarEditorForm(GuitarDefinition start)
        {
            _g = (start ?? GuitarDefinition.Template(RefProgram.CodeLower)).Clone();
            Text = "Definición de Guitarras";
            Width = 780; Height = 560;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(6, 6, 6, 0) };
            top.Controls.Add(new Label { Text = "Nombre", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            _name.Width = 170; top.Controls.Add(_name);
            top.Controls.Add(Btn("Plantilla…", 90, (s, e) => Template()));
            top.Controls.Add(Btn("Abrir…", 70, (s, e) => OpenFile()));
            top.Controls.Add(Btn("Importar .GTR…", 110, (s, e) => ImportGtr()));
            top.Controls.Add(Btn("Guardar…", 80, (s, e) => SaveFile()));

            var left = new GroupBox { Text = "Elementos disponibles", Dock = DockStyle.Left, Width = 230 };
            _avail.Dock = DockStyle.Fill; left.Controls.Add(_avail);
            _avail.DoubleClick += (s, e) => AddSelected();
            var mid = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 84, FlowDirection = FlowDirection.TopDown, Padding = new Padding(6, 60, 0, 0) };
            mid.Controls.Add(Btn(">", 70, (s, e) => AddSelected()));
            mid.Controls.Add(Btn("<", 70, (s, e) => RemoveSelected()));
            mid.Controls.Add(Btn("Arriba", 70, (s, e) => MoveSelected(-1)));
            mid.Controls.Add(Btn("Abajo", 70, (s, e) => MoveSelected(1)));
            mid.Controls.Add(Btn("Borrar todo", 70, (s, e) => { GuitarEdit.Clear(_g); Refresh2(-1); }));

            var comp = new GroupBox { Text = "Guitarra (de arriba abajo)", Dock = DockStyle.Fill };
            _comp.Dock = DockStyle.Fill; comp.Controls.Add(_comp);
            _comp.SelectedIndexChanged += (s, e) => LoadElement();

            var right = new TableLayoutPanel { Dock = DockStyle.Right, Width = 250, ColumnCount = 2, Padding = new Padding(6) };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80)); right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Func<string, Control, int> row = (label, c) =>
            {
                int r = right.RowCount++;
                right.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, r);
                c.Dock = DockStyle.Fill; right.Controls.Add(c, 1, r);
                return r;
            };
            right.Controls.Add(new Label { Text = "Elemento", Font = new Font(Font, FontStyle.Bold), AutoSize = true }, 0, right.RowCount++);
            row("Título", _title); row("Decimales", _dec); row("Texto", _text);
            right.Controls.Add(_second, 1, right.RowCount++); right.Controls.Add(_enabled, 1, right.RowCount++);
            right.Controls.Add(new Label { Text = "Formato y opciones", Font = new Font(Font, FontStyle.Bold), AutoSize = true, Margin = new Padding(0, 10, 0, 0) }, 0, right.RowCount++);
            row("Escala H", _hs); row("Escala V", _vs); row("Curv./peralte", _cs);
            right.Controls.Add(_singular, 1, right.RowCount++); right.Controls.Add(_curves, 1, right.RowCount++); right.Controls.Add(_frame, 1, right.RowCount++);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Width = 90 };
            buttons.Controls.Add(cancel); buttons.Controls.Add(ok);
            AcceptButton = ok; CancelButton = cancel;

            Controls.Add(comp); Controls.Add(right); Controls.Add(mid); Controls.Add(left); Controls.Add(top); Controls.Add(_msg); Controls.Add(buttons);
            foreach (Control c in new Control[] { _title, _text }) c.TextChanged += (s, e) => PushElement();
            _dec.ValueChanged += (s, e) => PushElement();
            _second.CheckedChanged += (s, e) => PushElement();
            _enabled.CheckedChanged += (s, e) => PushElement();
            Refresh2(_g.Elements.Count > 0 ? 0 : -1);
            Load2();
        }

        static Button Btn(string text, int w, EventHandler click) { var b = new Button { Text = text, Width = w, Height = 26 }; b.Click += click; return b; }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        void Load2()
        {
            _loading = true;
            _name.Text = _g.Name; _hs.Text = _g.HScale.ToString("0.##", Inv); _vs.Text = _g.VScale.ToString("0.##", Inv); _cs.Text = _g.CurvatureScale.ToString("0.##", Inv);
            _singular.Checked = _g.SingularPoints; _curves.Checked = _g.VerticalCurves; _frame.Checked = _g.Frame;
            _loading = false;
        }

        /// <summary>Vuelca los campos de la ventana en la guitarra.</summary>
        void Pull()
        {
            _g.Name = _name.Text.Trim().Length == 0 ? "Guitarra" : _name.Text.Trim();
            double v;
            if (double.TryParse(_hs.Text.Replace(',', '.'), NumberStyles.Float, Inv, out v) && v > 0) _g.HScale = v;
            if (double.TryParse(_vs.Text.Replace(',', '.'), NumberStyles.Float, Inv, out v) && v > 0) _g.VScale = v;
            if (double.TryParse(_cs.Text.Replace(',', '.'), NumberStyles.Float, Inv, out v) && v > 0) _g.CurvatureScale = v;
            _g.SingularPoints = _singular.Checked; _g.VerticalCurves = _curves.Checked; _g.Frame = _frame.Checked;
        }

        void Refresh2(int select)
        {
            _comp.Items.Clear();
            foreach (var e in _g.Elements) _comp.Items.Add(GuitarEdit.Describe(e));
            _avail.Items.Clear();
            foreach (var c in GuitarEdit.Available(_g)) _avail.Items.Add(c);
            _avail.DisplayMember = "Name";
            if (select >= 0 && select < _comp.Items.Count) _comp.SelectedIndex = select;
            LoadElement();
            _msg.Text = string.Join("\n", GuitarEdit.Check(_g).Take(2));
        }

        GuitarElement Current { get { int i = _comp.SelectedIndex; return i >= 0 && i < _g.Elements.Count ? _g.Elements[i] : null; } }

        void LoadElement()
        {
            _loading = true;
            var e = Current;
            _title.Enabled = _dec.Enabled = _text.Enabled = _second.Enabled = _enabled.Enabled = e != null;
            if (e != null)
            {
                _title.Text = e.Title; _dec.Value = Math.Max(0, Math.Min(6, e.Decimals)); _text.Text = e.Text; _second.Checked = e.Second; _enabled.Checked = e.Enabled;
                _text.Enabled = e.Type == GuitarElementType.User || e.Type == GuitarElementType.Parametric;
                _second.Enabled = e.Type == GuitarElementType.Terrain || e.Type == GuitarElementType.Grade;
            }
            _loading = false;
        }

        void PushElement()
        {
            if (_loading) return;
            var e = Current; if (e == null) return;
            int i = _comp.SelectedIndex;
            e.Title = _title.Text; e.Decimals = (int)_dec.Value; e.Text = _text.Text; e.Second = _second.Checked; e.Enabled = _enabled.Checked;
            _loading = true;
            _comp.Items[i] = GuitarEdit.Describe(e);
            _loading = false;
        }

        void AddSelected()
        {
            var c = _avail.SelectedItem as GuitarCatalogEntry; if (c == null) return;
            bool second = (c.Type == GuitarElementType.Terrain || c.Type == GuitarElementType.Grade) && _g.Elements.Any(e => e.Type == c.Type);
            int pos = GuitarEdit.Add(_g, c.Type, second, _comp.SelectedIndex);
            Refresh2(pos);
        }

        void RemoveSelected() { int i = _comp.SelectedIndex; if (i < 0) return; Refresh2(GuitarEdit.Remove(_g, i)); }

        void MoveSelected(int d) { int i = _comp.SelectedIndex; if (i < 0) return; Refresh2(GuitarEdit.Move(_g, i, d)); }

        void Replace(GuitarDefinition g) { _g = g; Refresh2(_g.Elements.Count > 0 ? 0 : -1); Load2(); }

        void Template()
        {
            var menu = new ContextMenuStrip();
            foreach (var t in GuitarDefinition.AllTemplates())
            {
                var tt = t;
                menu.Items.Add(tt.Name + (tt.Legacy.Length > 0 ? "  (la de siempre, " + tt.Legacy + ")" : ""), null, (s, e) => Replace(tt.Clone()));
            }
            menu.Show(Cursor.Position);
        }

        void OpenFile()
        {
            using (var dlg = new OpenFileDialog { Filter = "Guitarra IM-Terra (*.itgtr)|*.itgtr|Todos los ficheros|*.*", Title = "Abrir guitarra" })
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    try { Replace(GuitarFile.Load(dlg.FileName)); } catch (Exception ex) when (ex is FormatException || ex is IOException) { _msg.Text = ex.Message; }
        }

        void ImportGtr()
        {
            using (var dlg = new OpenFileDialog { Filter = "Guitarra de el programa de referencia (*.gtr)|*.gtr|Todos los ficheros|*.*", Title = "Importar guitarra de el programa de referencia" })
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    try
                    {
                        var r = GuitarFile.ImportGtr(dlg.FileName);
                        Replace(r.Guitar);
                        _msg.Text = string.Join("\n", r.Warnings.Take(2));
                    }
                    catch (Exception ex) when (ex is FormatException || ex is IOException) { _msg.Text = ex.Message; }
        }

        public void SaveFile()
        {
            Pull();
            using (var dlg = new SaveFileDialog { Filter = "Guitarra IM-Terra (*.itgtr)|*.itgtr", Title = "Guardar guitarra", FileName = _g.Name + ".itgtr" })
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    try { GuitarFile.Save(dlg.FileName, _g); SavedPath = dlg.FileName; _msg.Text = "Guardada en " + dlg.FileName; } catch (IOException ex) { _msg.Text = ex.Message; }
        }
    }
}
