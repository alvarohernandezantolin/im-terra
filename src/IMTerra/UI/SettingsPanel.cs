using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Autodesk.AutoCAD.EditorInput;
using IMTerra.Cad;

namespace IMTerra.UI
{
    /// <summary>
    /// Panel de opciones construido a partir de una clase de opciones (DisplayName, Category, Description):
    /// secciones con encabezado, casillas para Sí/No, botones de opción para enumerados cortos,
    /// campos numéricos con su unidad, capas con muestra de color y botón "Designar", colores ACI con
    /// el selector de AutoCAD y ficheros con "Examinar". Sustituye a la tabla del PropertyGrid.
    /// </summary>
    public class SettingsPanel : UserControl
    {
        static readonly Color Accent = Color.FromArgb(0x0B, 0x6F, 0xB8);
        static readonly Dictionary<string, string> Units = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "m", "m" }, { "m²", "m²" }, { "%", "%" }, { "grados", "°" }, { "x altura", "× altura" }, { "celdas", "celdas" }
        };

        readonly Panel _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        readonly TableLayoutPanel _table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Padding = new Padding(10, 4, 14, 10) };
        readonly ToolTip _tip = new ToolTip { AutoPopDelay = 15000, InitialDelay = 500 };
        readonly List<Field> _fields = new List<Field>();
        object _obj;
        bool _loading;

        /// <summary>Encabezados de sección (para el índice lateral del diálogo).</summary>
        public List<Control> SectionHeaders { get; } = new List<Control>();
        public List<string> SectionNames { get; } = new List<string>();

        /// <summary>Se ha cambiado algún valor (para refrescar la vista previa).</summary>
        public event EventHandler ValueChanged;

        /// <summary>Texto de ayuda de la opción bajo el ratón o con el foco.</summary>
        public event Action<string, string> HintChanged;

        public SettingsPanel()
        {
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 58));
            _scroll.Controls.Add(_table);
            Controls.Add(_scroll);
            BackColor = SystemColors.Window;
        }

        sealed class Field
        {
            public PropertyInfo Prop;
            public Control Label, Editor, Unit;
            public EnabledIfAttribute[] Conditions;
            public Action Load;
        }

        public void Bind(object obj)
        {
            _obj = obj;
            _loading = true;
            _table.SuspendLayout();
            foreach (Control c in _table.Controls.Cast<Control>().ToList()) c.Dispose();
            _table.Controls.Clear();
            _table.RowStyles.Clear();
            _table.RowCount = 0;
            _fields.Clear();
            SectionHeaders.Clear();
            SectionNames.Clear();

            var props = obj.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite && p.GetCustomAttribute<BrowsableAttribute>()?.Browsable != false)
                .Select((p, i) => new { p, i, cat = p.GetCustomAttribute<CategoryAttribute>()?.Category ?? "" })
                .ToList();
            // Orden de las categorías: el de su número ("1. ...") o el de aparición
            var cats = props.Select(x => x.cat).Distinct().OrderBy(c => c).ToList();
            bool multi = cats.Count > 1 || cats[0] != "";
            foreach (var cat in cats)
            {
                if (multi) AddHeader(CleanCategory(cat));
                foreach (var x in props.Where(x => x.cat == cat).OrderBy(x => x.i)) AddField(x.p);
            }
            _table.ResumeLayout(true);
            _loading = false;
            UpdateEnabled();
        }

        static string CleanCategory(string c)
        {
            if (string.IsNullOrEmpty(c)) return "General";
            int dot = c.IndexOf(". ");
            return dot > 0 && dot <= 3 && c.Take(dot).All(char.IsDigit) ? c.Substring(dot + 2) : c;
        }

        /// <summary>Alto de todas las opciones (para dimensionar el diálogo sin barra de desplazamiento).</summary>
        public int PreferredContentHeight => _table.PreferredSize.Height + 4;

        public void ScrollToSection(int i)
        {
            if (i < 0 || i >= SectionHeaders.Count) return;
            _scroll.AutoScrollPosition = new Point(0, SectionHeaders[i].Top);
        }

        void AddHeader(string text)
        {
            var h = new SectionHeader { Text = text, Dock = DockStyle.Fill, Height = 34, Margin = new Padding(0, SectionHeaders.Count == 0 ? 2 : 10, 0, 2) };
            int row = NewRow();
            _table.Controls.Add(h, 0, row);
            _table.SetColumnSpan(h, 3);
            SectionHeaders.Add(h);
            SectionNames.Add(text);
        }

        int NewRow()
        {
            _table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return _table.RowCount++;
        }

        void AddField(PropertyInfo p)
        {
            string name = p.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? p.Name;
            string desc = p.GetCustomAttribute<DescriptionAttribute>()?.Description ?? "";
            var f = new Field { Prop = p, Conditions = p.GetCustomAttributes<EnabledIfAttribute>().ToArray() };
            string unit = null;
            var t = p.PropertyType;
            var editorAttr = p.GetCustomAttribute<EditorAttribute>();
            string editor = editorAttr?.EditorTypeName ?? "";
            bool isColor = t == typeof(short) && name.IndexOf("Color", StringComparison.OrdinalIgnoreCase) >= 0;

            // Unidad entre paréntesis al final: "(m)", "(%)", "(grados)"...
            int par = name.LastIndexOf(" (");
            if (par > 0 && name.EndsWith(")"))
            {
                string u = name.Substring(par + 2, name.Length - par - 3);
                if (Units.TryGetValue(u, out var uu)) { unit = uu; name = name.Substring(0, par); }
                else if (isColor && u == "ACI") name = name.Substring(0, par);
            }
            if (name.StartsWith("Automático: ")) name = char.ToUpper(name[12]) + name.Substring(13);

            int row = NewRow();
            if (t == typeof(bool))
            {
                var cb = new CheckBox { Text = name, AutoSize = true, Margin = new Padding(3, 5, 3, 4) };
                f.Load = () => cb.Checked = (bool)p.GetValue(_obj);
                cb.CheckedChanged += (s, e) => Set(p, cb.Checked);
                f.Editor = cb;
                _table.Controls.Add(cb, 0, row);
                _table.SetColumnSpan(cb, 3);
            }
            else
            {
                var lbl = new Label { Text = name, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 6, 4) };
                f.Label = lbl;
                _table.Controls.Add(lbl, 0, row);
                Control ed;
                bool span = false;
                if (t.IsEnum) ed = EnumEditor(f, t, out span);
                else if (isColor) ed = ColorEditor(f);
                else if (t == typeof(double) || t == typeof(int) || t == typeof(short)) ed = NumberEditor(f, t);
                else if (editor.Contains(nameof(LayerListEditor))) { ed = LayerListBox(f); span = true; lbl.Anchor = AnchorStyles.Left | AnchorStyles.Top; }
                else if (editor.Contains(nameof(LayerNameEditor))) { ed = LayerCombo(f); span = true; }
                else if (editor.Contains(nameof(SurfaceFileEditor))) { ed = FileBox(f); span = true; }
                else if (editor.Contains(nameof(BoreholeLayerEditor))) ed = BoreholeLayerCombo(f);
                else if (editor.Contains(nameof(PointCodeEditor))) { ed = PointCodeCombo(f); span = true; }
                else if (p.Name == "TextStyle") ed = StyleCombo(f);
                else
                {
                    var tb = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(3, 3, 3, 3) };
                    f.Load = () => tb.Text = p.GetValue(_obj) as string ?? "";
                    tb.TextChanged += (s, e) => Set(p, tb.Text);
                    ed = tb;
                }
                f.Editor = ed;
                if (unit != null && !span)
                {
                    // Campo y unidad juntos: "150,0 m"
                    var ul = new Label { Text = unit, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(2, 6, 0, 0) };
                    var pair = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), Anchor = AnchorStyles.Left };
                    ed.Anchor = AnchorStyles.Left;
                    pair.Controls.Add(ed);
                    pair.Controls.Add(ul);
                    f.Unit = ul;
                    _table.Controls.Add(pair, 1, row);
                    _table.SetColumnSpan(pair, 2);
                }
                else
                {
                    _table.Controls.Add(ed, 1, row);
                    if (span) _table.SetColumnSpan(ed, 2);
                }
            }
            f.Load?.Invoke();
            _fields.Add(f);

            string title = name + (unit != null ? " (" + unit + ")" : "");
            foreach (var c in new[] { f.Label, f.Editor }.Where(c => c != null))
                HookHint(c, title, desc);
            if (desc.Length > 0)
            {
                if (f.Label != null) _tip.SetToolTip(f.Label, desc);
                if (f.Editor is CheckBox) _tip.SetToolTip(f.Editor, desc);
            }
        }

        void HookHint(Control c, string title, string desc)
        {
            c.MouseEnter += (s, e) => HintChanged?.Invoke(title, desc);
            c.Enter += (s, e) => HintChanged?.Invoke(title, desc);
            foreach (Control ch in c.Controls) HookHint(ch, title, desc);
        }

        void Set(PropertyInfo p, object v)
        {
            if (_loading) return;
            p.SetValue(_obj, v);
            // Una opción que cambia otras (p. ej. la escala recalcula la altura, spec 054) pide que se vuelvan a leer
            if (p.GetCustomAttribute<RefreshPropertiesAttribute>() != null)
            {
                _loading = true;
                try { foreach (var o in _fields) if (o.Prop != p) o.Load?.Invoke(); }
                finally { _loading = false; }
            }
            UpdateEnabled();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        void UpdateEnabled()
        {
            foreach (var f in _fields)
            {
                bool en = f.Conditions.All(c =>
                {
                    var other = _obj.GetType().GetProperty(c.Property);
                    var v = other?.GetValue(_obj);
                    return v == null || c.Values.Any(x => Equals(x, v));
                });
                foreach (var c in new[] { f.Label, f.Editor, f.Unit }.Where(c => c != null)) c.Enabled = en;
            }
        }

        // ---------- Editores

        Control NumberEditor(Field f, Type t)
        {
            var p = f.Prop;
            var lim = p.GetCustomAttribute<LimitsAttribute>();
            double cur = Convert.ToDouble(p.GetValue(_obj));
            double def = cur;
            try { def = Convert.ToDouble(p.GetValue(Activator.CreateInstance(_obj.GetType()))); } catch { }
            int dec = 0;
            if (t == typeof(double))
            {
                dec = Math.Max(Decimals(cur), Decimals(def));
                dec = Math.Max(dec, Math.Abs(def) >= 10 ? 1 : 2);
                dec = Math.Min(dec, 4);
            }
            double mag = Math.Max(Math.Abs(def), 1e-9);
            double inc = t != typeof(double) ? 1 : mag >= 20 ? 1 : mag >= 2 ? 0.5 : mag >= 0.5 ? 0.1 : Math.Pow(10, -dec);
            // decimales y salto pedidos por la propia opción (p. ej. una cota, cuyo valor por defecto no dice nada)
            var places = p.GetCustomAttribute<DecimalPlacesAttribute>();
            if (places != null) { dec = places.Places; inc = places.Increment; }
            var nud = new NumericUpDown
            {
                DecimalPlaces = dec,
                Increment = (decimal)Math.Max(inc, Math.Pow(10, -dec)),
                Minimum = (decimal)(lim?.Min ?? 0),
                Maximum = (decimal)(lim?.Max ?? (t == typeof(short) ? short.MaxValue : 1e7)),
                ThousandsSeparator = Math.Abs(def) >= 10000,
                TextAlign = HorizontalAlignment.Right,
                Width = 110,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(3, 3, 3, 3)
            };
            f.Load = () =>
            {
                decimal v = (decimal)Convert.ToDouble(p.GetValue(_obj));
                nud.Value = Math.Max(nud.Minimum, Math.Min(nud.Maximum, v));
            };
            nud.ValueChanged += (s, e) => Set(p, Convert.ChangeType(nud.Value, t, CultureInfo.InvariantCulture));
            // Al entrar en el campo (con el ratón o con Tab) se selecciona todo el número para reescribirlo
            bool entering = false;
            nud.Enter += (s, e) => { entering = true; nud.Select(0, nud.Text.Length); };
            nud.MouseUp += (s, e) => { if (entering) nud.Select(0, nud.Text.Length); entering = false; };
            nud.KeyDown += (s, e) => entering = false;
            // La vista previa sigue lo que se escribe, sin esperar a salir del campo
            nud.KeyUp += (s, e) =>
            {
                if (decimal.TryParse(nud.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal v) && v >= nud.Minimum && v <= nud.Maximum)
                    Set(p, Convert.ChangeType(v, t, CultureInfo.InvariantCulture));
            };
            return nud;
        }

        static int Decimals(double x)
        {
            for (int d = 0; d < 4; d++)
            {
                double s = x * Math.Pow(10, d);
                if (Math.Abs(s - Math.Round(s)) < 1e-7) return d;
            }
            return 4;
        }

        static string EnumText(Type t, object v)
        {
            var fi = t.GetField(Enum.GetName(t, v) ?? "");
            return fi?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? v.ToString();
        }

        Control EnumEditor(Field f, Type t, out bool span)
        {
            var p = f.Prop;
            // Los valores marcados [Browsable(false)] se conservan para leer configuraciones antiguas, pero no se ofrecen
            var values = Enum.GetValues(t).Cast<object>()
                .Where(v => t.GetField(Enum.GetName(t, v) ?? "")?.GetCustomAttribute<BrowsableAttribute>()?.Browsable != false).ToList();
            var texts = values.Select(v => EnumText(t, v)).ToList();
            if (values.Count > 4)
            {
                span = false;
                var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
                cb.Items.AddRange(texts.Cast<object>().ToArray());
                f.Load = () => cb.SelectedIndex = values.IndexOf(p.GetValue(_obj));
                cb.SelectedIndexChanged += (s, e) => { if (cb.SelectedIndex >= 0) Set(p, values[cb.SelectedIndex]); };
                return cb;
            }
            // Botones de opción: en una fila si los textos son cortos, en dos columnas si son cuatro
            // palabras cortas y, si no, uno debajo de otro
            span = true;
            int cols = texts.Sum(x => x.Length) <= 20 ? values.Count : values.Count == 4 && texts.Max(x => x.Length) <= 12 ? 2 : 1;
            var grid = new TableLayoutPanel { ColumnCount = cols, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 2) };
            for (int c = 0; c < cols; c++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var radios = new List<RadioButton>();
            for (int i = 0; i < values.Count; i++)
            {
                var rb = new RadioButton { Text = texts[i], AutoSize = true, Margin = new Padding(3, 3, 12, 1), Tag = values[i] };
                rb.CheckedChanged += (s, e) => { if (rb.Checked) Set(p, rb.Tag); };
                radios.Add(rb);
                grid.Controls.Add(rb, i % cols, i / cols);
            }
            f.Load = () => { var v = p.GetValue(_obj); foreach (var rb in radios) rb.Checked = Equals(rb.Tag, v); };
            if (cols < values.Count && f.Label != null) f.Label.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            return grid;
        }

        Control ColorEditor(Field f)
        {
            var p = f.Prop;
            var btn = new Button { Width = 110, Height = 25, Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleRight, FlatStyle = FlatStyle.Standard, UseVisualStyleBackColor = true };
            short value = 7;
            btn.Paint += (s, e) =>
            {
                var r = new Rectangle(7, (btn.Height - 13) / 2, 22, 13);
                using (var b = new SolidBrush(CadUtil.AciColor(value))) e.Graphics.FillRectangle(b, r);
                e.Graphics.DrawRectangle(Pens.Gray, r);
            };
            f.Load = () => { value = (short)p.GetValue(_obj); btn.Text = AciName(value) + "  "; btn.Invalidate(); };
            btn.Click += (s, e) =>
            {
                var dlg = new Autodesk.AutoCAD.Windows.ColorDialog
                {
                    Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, value),
                    IncludeByBlockByLayer = false
                };
                if (dlg.ShowDialog() != DialogResult.OK) return;
                short aci = dlg.Color.IsByAci ? dlg.Color.ColorIndex : (short)Autodesk.AutoCAD.Colors.EntityColor.LookUpAci(dlg.Color.ColorValue.R, dlg.Color.ColorValue.G, dlg.Color.ColorValue.B);
                value = aci;
                btn.Text = AciName(aci) + "  ";
                btn.Invalidate();
                Set(p, aci);
            };
            return btn;
        }

        static string AciName(short i)
        {
            switch (i)
            {
                case 1: return "Rojo";
                case 2: return "Amarillo";
                case 3: return "Verde";
                case 4: return "Cyan";
                case 5: return "Azul";
                case 6: return "Magenta";
                case 7: return "Blanco";
                default: return "Color " + i;
            }
        }

        Control LayerCombo(Field f)
        {
            var p = f.Prop;
            var colors = CadUtil.LayerColors();
            var row = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 17, Margin = new Padding(3, 3, 3, 3) };
            foreach (var n in colors.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase)) cb.Items.Add(n);
            cb.DrawItem += (s, e) =>
            {
                e.DrawBackground();
                if (e.Index < 0) return;
                string n = (string)cb.Items[e.Index];
                var r = new Rectangle(e.Bounds.X + 3, e.Bounds.Y + 3, 14, e.Bounds.Height - 6);
                using (var b = new SolidBrush(colors.TryGetValue(n, out var c) ? c : Color.White)) e.Graphics.FillRectangle(b, r);
                e.Graphics.DrawRectangle(Pens.Gray, r);
                TextRenderer.DrawText(e.Graphics, n, e.Font, new Point(e.Bounds.X + 22, e.Bounds.Y + 1), e.ForeColor);
            };
            f.Load = () => cb.Text = p.GetValue(_obj) as string ?? "";
            cb.TextChanged += (s, e) => Set(p, cb.Text);
            var pick = PickButton("Designar un objeto del dibujo para usar su capa");
            pick.Click += (s, e) =>
            {
                var layers = PickLayers(false);
                if (layers.Count > 0) cb.Text = layers[0];
            };
            row.Controls.Add(cb, 0, 0);
            row.Controls.Add(pick, 1, 0);
            return row;
        }

        /// <summary>Código de punto: se escribe o se elige entre los que hay en el dibujo.</summary>
        Control PointCodeCombo(Field f)
        {
            var p = f.Prop;
            var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Dock = DockStyle.Fill, Margin = new Padding(3) };
            foreach (var code in CodeBreakOptions.DrawingCodes) cb.Items.Add(code);
            f.Load = () => cb.Text = p.GetValue(_obj) as string ?? "";
            cb.TextChanged += (s, e) => Set(p, cb.Text);
            return cb;
        }

        Control LayerListBox(Field f)
        {
            var p = f.Prop;
            var row = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, Height = 104, Margin = new Padding(0) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var cl = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, Margin = new Padding(3) };
            foreach (var n in CadUtil.LayerNames()) cl.Items.Add(n);
            f.Load = () =>
            {
                var sel = new HashSet<string>(LayerListEditor.SplitLayers(p.GetValue(_obj) as string), StringComparer.OrdinalIgnoreCase);
                foreach (var n in sel) if (!cl.Items.Cast<string>().Contains(n, StringComparer.OrdinalIgnoreCase)) cl.Items.Add(n);
                for (int i = 0; i < cl.Items.Count; i++) cl.SetItemChecked(i, sel.Contains((string)cl.Items[i]));
            };
            cl.ItemCheck += (s, e) =>
            {
                if (_loading) return;
                // ItemCheck llega antes de aplicar el cambio: se compone la lista con el valor nuevo
                var names = new List<string>();
                for (int i = 0; i < cl.Items.Count; i++)
                {
                    bool on = i == e.Index ? e.NewValue == CheckState.Checked : cl.GetItemChecked(i);
                    if (on) names.Add((string)cl.Items[i]);
                }
                Set(p, string.Join(",", names));
            };
            var pick = PickButton("Designar objetos del dibujo para marcar sus capas");
            pick.Anchor = AnchorStyles.Top;
            pick.Click += (s, e) =>
            {
                foreach (var n in PickLayers(true))
                {
                    int i = cl.Items.IndexOf(n);
                    if (i < 0) i = cl.Items.Add(n);
                    cl.SetItemChecked(i, true);
                }
            };
            row.Controls.Add(cl, 0, 0);
            row.Controls.Add(pick, 1, 0);
            return row;
        }

        Control StyleCombo(Field f)
        {
            var p = f.Prop;
            var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Dock = DockStyle.Fill };
            foreach (var n in CadUtil.TextStyleNames()) cb.Items.Add(n);
            f.Load = () => cb.Text = p.GetValue(_obj) as string ?? "";
            cb.TextChanged += (s, e) => Set(p, cb.Text);
            return cb;
        }

        /// <summary>Las capas de geotecnia que hay en el dibujo (spec 048).</summary>
        Control BoreholeLayerCombo(Field f)
        {
            var p = f.Prop;
            var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Dock = DockStyle.Fill };
            foreach (var n in Cad.GeotechService.Layers(Cad.CadUtil.Doc.Database)) cb.Items.Add(n);
            f.Load = () => cb.Text = p.GetValue(_obj) as string ?? "";
            cb.TextChanged += (s, e) => Set(p, cb.Text);
            return cb;
        }

        Control FileBox(Field f)
        {
            var p = f.Prop;
            var row = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var tb = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(3) };
            f.Load = () => tb.Text = p.GetValue(_obj) as string ?? "";
            tb.TextChanged += (s, e) => Set(p, tb.Text);
            var browse = new Button { Text = "Examinar...", AutoSize = true, Margin = new Padding(2, 2, 0, 2) };
            browse.Click += (s, e) =>
            {
                using (var dlg = new OpenFileDialog { Filter = Core.SurfaceIO.OpenFilter, Title = "Superficie o malla" })
                    if (dlg.ShowDialog(FindForm()) == DialogResult.OK) tb.Text = dlg.FileName;
            };
            var clear = new Button { Text = "✕", Width = 26, Margin = new Padding(2, 2, 0, 2) };
            _tip.SetToolTip(clear, "Quitar");
            clear.Click += (s, e) => tb.Text = "";
            row.Controls.Add(tb, 0, 0);
            row.Controls.Add(browse, 1, 0);
            row.Controls.Add(clear, 2, 0);
            return row;
        }

        Button PickButton(string tip)
        {
            var b = new Button { Text = "Designar <", AutoSize = true, Margin = new Padding(2, 2, 0, 2) };
            _tip.SetToolTip(b, tip);
            return b;
        }

        /// <summary>Oculta el diálogo, deja designar en el dibujo y devuelve las capas de lo designado.</summary>
        List<string> PickLayers(bool many)
        {
            var res = new List<string>();
            var form = FindForm();
            try
            {
                var doc = CadUtil.Doc;
                var ed = doc.Editor;
                using (ed.StartUserInteraction(form))
                {
                    var ids = new List<Autodesk.AutoCAD.DatabaseServices.ObjectId>();
                    if (many)
                    {
                        var r = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nDesigne objetos para tomar sus capas: " });
                        if (r.Status == PromptStatus.OK) ids.AddRange(r.Value.GetObjectIds());
                    }
                    else
                    {
                        var r = ed.GetEntity("\nDesigne un objeto para tomar su capa: ");
                        if (r.Status == PromptStatus.OK) ids.Add(r.ObjectId);
                    }
                    using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                    {
                        foreach (var id in ids)
                        {
                            var ent = (Autodesk.AutoCAD.DatabaseServices.Entity)tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead);
                            if (!res.Contains(ent.Layer, StringComparer.OrdinalIgnoreCase)) res.Add(ent.Layer);
                        }
                        tr.Commit();
                    }
                }
            }
            catch (Exception ex) { CadUtil.Msg("No se pudo designar: " + ex.Message); }
            return res;
        }

        /// <summary>Encabezado de sección: texto en negrita de color y línea fina debajo.</summary>
        sealed class SectionHeader : Control
        {
            public SectionHeader()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent?.BackColor ?? SystemColors.Window);
                using (var font = new Font("Segoe UI Semibold", 10.5f))
                    TextRenderer.DrawText(e.Graphics, Text, font, new Point(0, 6), Accent);
                using (var pen = new Pen(Color.FromArgb(0xD0, 0xD7, 0xDE)))
                    e.Graphics.DrawLine(pen, 0, Height - 3, Width, Height - 3);
            }
        }
    }
}
