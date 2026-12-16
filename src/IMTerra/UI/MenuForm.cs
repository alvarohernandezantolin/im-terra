using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Cuadro de <c>ITMENU</c> (spec 065, T5.2; RF-4, RF-5, RF-8, RF-11): cinta y menú de la barra sí/no, un árbol de casillas pestaña ▸
    /// panel y, a la derecha, una vista previa esquemática de lo elegido (barra de menús con o sin «IM-Terra» y una franja por pestaña
    /// visible con sus paneles) que se redibuja con cada casilla. Las reglas de las casillas están en el núcleo (<see cref="MenuEdit"/>);
    /// Aceptar no deja ocultarlo todo (RF-8). Si la barra de menús del CAD está oculta (<c>MENUBAR</c> = 0), ofrece mostrarla, sin marcar.
    /// Orden a gusto del usuario (T7.5; RF-13 a RF-16, D-8 c): página «Cinta» con «Subir», «Bajar» y «Llevar a…» junto al árbol, y página
    /// «Barra de menús» con los submenús de primer nivel y sus «Subir» y «Bajar»; en esa página la vista previa despliega el menú.
    /// </summary>
    public class MenuForm : Form
    {
        readonly MenuOptions _o;
        readonly IReadOnlyList<CommandTab> _tabs;
        readonly CheckBox _ribbon = new CheckBox { Text = "Mostrar en la cinta" };
        readonly CheckBox _bar = new CheckBox { Text = "Mostrar en la barra de menús" };
        readonly CheckBox _menubar = new CheckBox { Text = "Mostrar la barra de menús (MENUBAR = 1)" };
        readonly TreeView _tree = new TreeView { CheckBoxes = true, HideSelection = false, Dock = DockStyle.Fill };
        readonly ListBox _barList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly TabControl _pages = new TabControl();
        readonly TabPage _ribbonPage = new TabPage("Cinta"), _barPage = new TabPage("Barra de menús");
        readonly Button _up = new Button { Text = "Subir", AutoSize = true }, _down = new Button { Text = "Bajar", AutoSize = true };
        readonly Button _moveTo = new Button { Text = "Llevar a…", AutoSize = true };
        readonly Button _barUp = new Button { Text = "Subir", AutoSize = true }, _barDown = new Button { Text = "Bajar", AutoSize = true };
        readonly ContextMenuStrip _moveMenu = new ContextMenuStrip();
        readonly List<string> _barTitles;
        readonly Panel _preview = new Panel { BackColor = Previews.Background };
        readonly Label _err = new Label { ForeColor = Color.Firebrick };
        readonly bool _offerMenubar;
        bool _refreshing;

        /// <summary>Opciones elegidas (tras Aceptar).</summary>
        public MenuOptions Result { get; private set; }

        /// <summary>El usuario pidió mostrar la barra de menús del CAD (RF-5).</summary>
        public bool ShowMenuBarVariable => _offerMenubar && _menubar.Checked;   // no Visible: con el cuadro cerrado vale false

        /// <summary>Para la sonda: marca o desmarca «Mostrar la barra de menús».</summary>
        public void SetMenuBarVariable(bool show) { _menubar.Checked = show; }

        /// <param name="options">Se trabaja sobre una copia: lo de fuera no cambia hasta Aceptar.</param>
        /// <param name="menubar">Valor de <c>MENUBAR</c> en el CAD (0: la barra de menús está oculta).</param>
        public MenuForm(MenuOptions options, IReadOnlyList<CommandTab> tabs, int menubar)
        {
            _o = AppSettings.Clone(options ?? new MenuOptions());
            _tabs = tabs;
            _offerMenubar = menubar == 0;
            SuspendLayout();
            TraceUi.Setup(this, "Cinta y menú de IM-Terra", 820, 530);
            // Medidas pensadas a 96 ppp y escaladas a mano con los ppp de la pantalla (125 %…): el escalado automático de Windows
            // agrandaba dos veces el bloque de pestañas, que tapaba la vista previa y «Restablecer»
            AutoScaleMode = AutoScaleMode.None;
            if (TestScale > 0) { _k = TestScale; Font = new Font(Font.FontFamily, Font.Size * TestScale); }
            else using (var g = CreateGraphics()) _k = g.DpiX / 96f;
            ClientSize = new Size(S(820), S(530));

            _ribbon.SetBounds(S(10), S(8), S(330), S(22));
            _bar.SetBounds(S(10), S(32), S(330), S(22));
            _menubar.SetBounds(S(28), S(56), S(312), S(22));
            _menubar.Visible = _offerMenubar;
            Controls.Add(_ribbon); Controls.Add(_bar); Controls.Add(_menubar);

            _barTitles = BarMenu.TopTitles(BarMenu.Tree(CommandTable.Panels));
            _pages.SetBounds(S(10), S(82), S(330), S(366));
            _ribbonPage.Controls.Add(_tree);
            _ribbonPage.Controls.Add(ButtonRow(_up, _down, _moveTo));
            _barPage.Controls.Add(_barList);
            _barPage.Controls.Add(ButtonRow(_barUp, _barDown));
            _pages.TabPages.Add(_ribbonPage); _pages.TabPages.Add(_barPage);
            _pages.SelectedIndexChanged += (s, e) => { UpdateButtons(); _preview.Invalidate(); };
            Controls.Add(_pages);
            _up.Click += (s, e) => Up();
            _down.Click += (s, e) => Down();
            _barUp.Click += (s, e) => Up();
            _barDown.Click += (s, e) => Down();
            _moveTo.Click += (s, e) => ShowMoveMenu();
            _tree.AfterSelect += (s, e) => UpdateButtons();
            _barList.SelectedIndexChanged += (s, e) => { UpdateButtons(); _preview.Invalidate(); };
            FillTree(null);
            FillBar(null);

            _preview.SetBounds(S(350), S(8), S(460), S(438));
            _preview.Paint += (s, e) => PaintPreview(e.Graphics, _preview.ClientRectangle);
            Controls.Add(_preview);

            _err.SetBounds(S(10), S(452), S(800), S(36)); Controls.Add(_err);
            var reset = TraceUi.Btn(this, "Restablecer", S(10), S(494), S(110), ResetAll);
            var ok = TraceUi.Btn(this, "Aceptar", S(620), S(494), S(90), Accept);
            var cancel = TraceUi.Btn(this, "Anular", S(720), S(494), S(90), () => { DialogResult = DialogResult.Cancel; Close(); });
            reset.Height = ok.Height = cancel.Height = S(28);
            AcceptButton = ok; CancelButton = cancel;

            _ribbon.CheckedChanged += (s, e) => { if (!_refreshing) SetRibbon(_ribbon.Checked); };
            _bar.CheckedChanged += (s, e) => { if (!_refreshing) SetMenuBar(_bar.Checked); };
            _tree.AfterCheck += (s, e) =>
            {
                if (_refreshing || e.Node == null) return;
                if (e.Node.Tag is CommandTab tab) SetTab(tab.Id, e.Node.Checked);
                else if (e.Node.Tag is CommandPanel panel) SetPanel(panel.Title, e.Node.Checked);
            };
            ResumeLayout(false);
            Refresh2();
            // El árbol se abre por arriba (al expandirlo, Windows lo deja desplazado al final)
            HandleCreated += (s, e) => { if (_tree.SelectedNode == null && _tree.Nodes.Count > 0) _tree.TopNode = _tree.Nodes[0]; };
            Load += (s, e) => { if (_tree.SelectedNode == null && _tree.Nodes.Count > 0) _tree.TopNode = _tree.Nodes[0]; };
        }

        /// <summary>Para las capturas de la sonda: simula otra escala de pantalla (1,25 = 125 %); 0, la de la pantalla.</summary>
        public static float TestScale;
        float _k = 1;
        int S(int v) => (int)Math.Round(v * _k);

        /// <summary>
        /// Para la sonda: controles del cuadro que se montan uno sobre otro o se salen de la ventana (vacía si el cuadro está bien).
        /// </summary>
        public List<string> LayoutProblems()
        {
            var res = new List<string>();
            var cs = Controls.Cast<Control>().Where(c => c.Visible || c == _menubar).ToList();
            var client = new Rectangle(Point.Empty, ClientSize);
            for (int i = 0; i < cs.Count; i++)
            {
                if (!client.Contains(cs[i].Bounds)) res.Add(Name(cs[i]) + " se sale de la ventana " + cs[i].Bounds + " / " + client);
                for (int j = i + 1; j < cs.Count; j++)
                    if (cs[i].Bounds.IntersectsWith(cs[j].Bounds)) res.Add(Name(cs[i]) + " " + cs[i].Bounds + " tapa " + Name(cs[j]) + " " + cs[j].Bounds);
            }
            return res;
        }

        static string Name(Control c) => c.Text.Length > 0 ? "«" + c.Text + "»" : c.GetType().Name;

        static FlowLayoutPanel ButtonRow(params Button[] buttons)
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(0, 2, 0, 0) };
            row.Controls.AddRange(buttons);
            return row;
        }

        /// <summary>Árbol pestaña ▸ panel en el orden actual (<see cref="MenuLayout.Arrange"/>), con la selección en <paramref name="key"/>.</summary>
        void FillTree(string key)
        {
            _refreshing = true;
            try
            {
                _tree.BeginUpdate();
                _tree.Nodes.Clear();
                TreeNode select = null;
                foreach (var t in MenuLayout.Arrange(_o, _tabs))
                {
                    var tn = new TreeNode(t.Title) { Tag = t };
                    if (key == t.Id) select = tn;
                    foreach (var p in t.Panels)
                    {
                        var pn = new TreeNode(p.Title) { Tag = p };
                        if (key == p.Title) select = pn;
                        tn.Nodes.Add(pn);
                    }
                    _tree.Nodes.Add(tn);
                }
                _tree.ExpandAll();
                if (select != null) { _tree.SelectedNode = select; select.EnsureVisible(); }
                _tree.EndUpdate();
            }
            finally { _refreshing = false; }
            UpdateButtons();
        }

        void FillBar(string key)
        {
            _barList.BeginUpdate();
            _barList.Items.Clear();
            foreach (var t in MenuEdit.BarTitles(_o, _barTitles)) _barList.Items.Add(t);
            if (key != null) _barList.SelectedItem = key;
            _barList.EndUpdate();
            UpdateButtons();
        }

        /// <summary>Id de la pestaña o título del panel elegido en el árbol.</summary>
        string SelectedKey()
        {
            var n = _tree.SelectedNode;
            return n == null ? null : n.Tag is CommandTab t ? t.Id : ((CommandPanel)n.Tag).Title;
        }

        void UpdateButtons()
        {
            var n = _tree.SelectedNode;
            _up.Enabled = _down.Enabled = n != null && _o.ShowRibbon;
            _moveTo.Enabled = n != null && n.Tag is CommandPanel && _o.ShowRibbon;
            _barUp.Enabled = _barDown.Enabled = _barList.SelectedIndex >= 0;
        }

        /// <summary>«Restablecer»: todo a la vista y el orden de siempre (D-2, RF-16).</summary>
        public void ResetAll()
        {
            MenuEdit.Reset(_o);
            FillTree(SelectedKey());
            FillBar(_barList.SelectedItem as string);
            Refresh2();
        }

        // Orden (T7.5). La sonda los usa igual que los botones.

        /// <summary>La página «Barra de menús» está delante.</summary>
        public bool BarPage { get => _pages.SelectedTab == _barPage; set => _pages.SelectedTab = value ? _barPage : _ribbonPage; }

        /// <summary>Elige en el árbol una pestaña (por <c>Id</c>) o un panel (por título).</summary>
        public void Select(string key)
        {
            BarPage = false;
            FillTree(key);
            Refresh2();
        }

        /// <summary>Elige un submenú en la lista de la barra.</summary>
        public void SelectBar(string title)
        {
            BarPage = true;
            _barList.SelectedItem = title;
        }

        public void Up() { Move(-1); }
        public void Down() { Move(+1); }

        void Move(int delta)
        {
            string error = null;
            if (BarPage)
            {
                var title = _barList.SelectedItem as string;
                if (title == null) return;
                error = MenuEdit.MoveBar(_o, _barTitles, title, Math.Max(0, _barList.SelectedIndex + delta));
                if (error == null) FillBar(title);
            }
            else
            {
                var n = _tree.SelectedNode;
                if (n == null) return;
                string key = SelectedKey();
                if (n.Tag is CommandTab tab) error = MenuEdit.MoveTab(_o, _tabs, tab.Id, Math.Max(0, n.Index + delta));
                else error = MenuEdit.MovePanel(_o, _tabs, key, ((CommandTab)n.Parent.Tag).Id, Math.Max(0, n.Index + delta));
                if (error == null) FillTree(key);
            }
            Refresh2();
            if (error != null) _err.Text = error;
        }

        /// <summary>Lleva el panel elegido al final de la pestaña <paramref name="tabId"/>.</summary>
        public void MoveTo(string tabId)
        {
            var n = _tree.SelectedNode;
            if (n == null || !(n.Tag is CommandPanel p)) return;
            string error = MenuEdit.MovePanel(_o, _tabs, p.Title, tabId, int.MaxValue);
            if (error == null) FillTree(p.Title);
            Refresh2();
            if (error != null) _err.Text = error;
        }

        void ShowMoveMenu()
        {
            var n = _tree.SelectedNode;
            if (n == null || !(n.Tag is CommandPanel)) return;
            string current = ((CommandTab)n.Parent.Tag).Id;
            _moveMenu.Items.Clear();
            foreach (var t in MenuLayout.Arrange(_o, _tabs).Where(t => t.Id != current))
            {
                string id = t.Id;
                _moveMenu.Items.Add(t.Title, null, (s, e) => MoveTo(id));
            }
            _moveMenu.Show(_moveTo, new Point(0, _moveTo.Height));
        }

        // Cambios (los usa también la sonda para simular las casillas)
        public void SetRibbon(bool show) { _o.ShowRibbon = show; Refresh2(); }
        public void SetMenuBar(bool show) { _o.ShowMenuBar = show; Refresh2(); }
        public void SetTab(string id, bool check) { MenuEdit.CheckTab(_o, MenuLayout.Arrange(_o, _tabs).First(t => t.Id == id), check); Refresh2(); }
        public void SetPanel(string title, bool check)
        {
            var tab = MenuLayout.Arrange(_o, _tabs).First(t => t.Panels.Any(p => p.Title == title));
            MenuEdit.CheckPanel(_o, tab, tab.Panels.First(p => p.Title == title), check);
            Refresh2();
        }

        /// <summary>Opciones tal como están ahora en el cuadro (sin aceptar).</summary>
        public MenuOptions Current => AppSettings.Clone(_o);

        /// <summary>Pone las casillas como dicen las opciones, avisa de RF-8 y redibuja la vista previa.</summary>
        void Refresh2()
        {
            _refreshing = true;
            try
            {
                _ribbon.Checked = _o.ShowRibbon;
                _bar.Checked = _o.ShowMenuBar;
                _menubar.Enabled = _o.ShowMenuBar;
                _tree.Enabled = _o.ShowRibbon;
                _barList.Enabled = _o.ShowMenuBar;
                foreach (TreeNode tn in _tree.Nodes)
                {
                    var tab = (CommandTab)tn.Tag;
                    tn.Checked = MenuEdit.TabChecked(_o, tab);
                    foreach (TreeNode pn in tn.Nodes) pn.Checked = MenuEdit.PanelChecked(_o, tab, (CommandPanel)pn.Tag);
                }
            }
            finally { _refreshing = false; }
            _err.Text = MenuLayout.CanAccept(_o, _tabs) ? "" : MenuEdit.NothingVisible;
            UpdateButtons();
            _preview.Invalidate();
        }

        /// <summary>Aceptar (también para la sonda): no deja ocultarlo todo (RF-8).</summary>
        public void Accept()
        {
            if (!MenuLayout.CanAccept(_o, _tabs)) { _err.Text = MenuEdit.NothingVisible; return; }
            Result = AppSettings.Clone(_o);
            DialogResult = DialogResult.OK; Close();
        }

        /// <summary>Vista previa a un mapa de bits (para la sonda).</summary>
        public Bitmap RenderPreview()
        {
            var bmp = new Bitmap(_preview.Width, _preview.Height);
            using (var g = Graphics.FromImage(bmp)) PaintPreview(g, new Rectangle(0, 0, bmp.Width, bmp.Height));
            return bmp;
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }

        /// <summary>
        /// Esquema: la barra de menús del CAD con «IM-Terra» al final (o sin él), y debajo una franja por pestaña visible con su título y
        /// sus paneles en recuadros; al pie, cuántas pestañas y paneles se ven y cuáles están ocultas.
        /// </summary>
        void PaintPreview(Graphics g, Rectangle r)
        {
            g.Clear(Previews.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var visible = MenuLayout.VisibleTabs(_o, _tabs);
            // Se prueba con letra cada vez menor hasta que todo cabe (sin solapes); con la menor, lo que no quepa se corta abajo
            foreach (float size in new[] { 7.5f, 7f, 6.5f, 6f })
            {
                using (var f = new Font("Segoe UI", size))
                using (var fb = new Font("Segoe UI", size, FontStyle.Bold))
                {
                    if (!Draw(g, r, visible, f, fb, size > 6f)) return;
                }
            }
        }

        /// <summary>Dibuja la vista previa con esa letra. Si <paramref name="measureOnly"/> y no cabe, no dibuja nada y devuelve true (probar con letra menor).</summary>
        bool Draw(Graphics g, Rectangle r, IReadOnlyList<CommandTab> visible, Font f, Font fb, bool measureOnly)
        {
            float lh = (float)Math.Ceiling(f.GetHeight(g)) + 2, pad = 6, gap = 3;
            float left = r.Left + pad, right = r.Right - pad;

            // Alto de cada franja: título de la pestaña y sus paneles en filas que caben a lo ancho
            var layout = new List<List<RectangleF>>();
            float need = 0;
            foreach (var t in visible)
            {
                var boxes = new List<RectangleF>();
                float x = left, y = lh + 2;
                foreach (var p in t.Panels)
                {
                    float w = g.MeasureString(p.Title, f).Width + 6;
                    if (x > left && x + w > right) { x = left; y += lh + 2; }
                    boxes.Add(new RectangleF(x, y, Math.Min(w, right - left), lh));
                    x += w + gap;
                }
                layout.Add(boxes);
                need += (boxes.Count > 0 ? boxes[boxes.Count - 1].Bottom : lh) + 6;
            }
            float barH = lh + 4, top0 = r.Top + pad + barH + lh + 6, bottom = r.Bottom - (2 * lh + 6);
            if (measureOnly && need > bottom - top0) return true;

            using (var text = new SolidBrush(Color.Gainsboro))
            using (var faint = new SolidBrush(Color.FromArgb(120, 134, 148)))
            using (var accent = new SolidBrush(Color.Gold))
            using (var line = new Pen(Color.FromArgb(90, 104, 118)))
            {
                // Barra de menús: «IM-Terra» al final y siempre entero; los menús del CAD, los que quepan delante
                var barRect = new RectangleF(left, r.Top + pad, right - left, barH);
                using (var b = new SolidBrush(Color.FromArgb(52, 61, 72))) g.FillRectangle(b, barRect);
                float own = _o.ShowMenuBar ? g.MeasureString(BarMenu.RootTitle, fb).Width + 8 : 0;
                float x = barRect.Left + 4;
                foreach (var m in new[] { "Archivo", "Edición", "Ver", "Insertar", "Formato", "Herramientas", "Dibujo" })
                {
                    float w = g.MeasureString(m, f).Width + 4;
                    if (x + w + own + 12 > barRect.Right) { g.DrawString("…", f, faint, x, barRect.Top + 2); x += 12; break; }
                    g.DrawString(m, f, faint, x, barRect.Top + 2);
                    x += w;
                }
                float ox = 0;
                if (_o.ShowMenuBar)
                {
                    ox = Math.Min(x + 4, barRect.Right - own);
                    using (var b = new SolidBrush(Color.FromArgb(90, 74, 20))) g.FillRectangle(b, ox, barRect.Top + 1, own, barH - 2);
                    g.DrawString(BarMenu.RootTitle, fb, accent, ox + 4, barRect.Top + 2);
                }
                g.DrawString(_o.ShowMenuBar ? "Barra de menús: con «IM-Terra»" : "Barra de menús: sin «IM-Terra»", f, text, left, barRect.Bottom + 2);

                // Cinta: una franja por pestaña visible
                float top = top0;
                if (!_o.ShowRibbon || visible.Count == 0)
                    g.DrawString(_o.ShowRibbon ? "Cinta: ninguna pestaña de IM-Terra a la vista" : "Cinta: IM-Terra no se muestra", f, text, left, top);
                else
                {
                    var clip = g.Clip;
                    g.SetClip(new RectangleF(r.Left, top, r.Width, bottom - top));
                    for (int i = 0; i < visible.Count; i++)
                    {
                        var t = visible[i];
                        float tw = g.MeasureString(t.Title, fb).Width + 8;
                        using (var b = new SolidBrush(Color.FromArgb(60, 70, 82))) g.FillRectangle(b, left, top, tw, lh);
                        g.DrawString(t.Title, fb, accent, left + 4, top + 1);
                        float h = lh;
                        for (int k = 0; k < t.Panels.Count; k++)
                        {
                            var box = layout[i][k];
                            var rb = new RectangleF(box.X, top + box.Y, box.Width, box.Height);
                            g.DrawRectangle(line, rb.X, rb.Y, rb.Width, rb.Height);
                            g.DrawString(t.Panels[k].Title, f, text, new RectangleF(rb.X + 3, rb.Y + 1, rb.Width - 4, rb.Height));
                            h = Math.Max(h, box.Bottom);
                        }
                        top += h + 6;
                    }
                    g.Clip = clip;
                }

                // Pie
                int panels = visible.Sum(t => t.Panels.Count), all = _tabs.Sum(t => t.Panels.Count);
                var hidden = _tabs.Where(t => visible.All(v => v.Id != t.Id)).Select(t => t.Title).ToList();
                float foot = r.Bottom - (2 * lh + 4);
                g.DrawLine(line, left, foot, right, foot);
                g.DrawString(visible.Count + " de " + _tabs.Count + " pestañas y " + panels + " de " + all + " paneles a la vista", f, text, left, foot + 2);
                if (hidden.Count > 0)
                    g.DrawString("Ocultas: " + string.Join(", ", hidden), f, faint, new RectangleF(left, foot + 2 + lh, right - left, lh));

                // Página «Barra de menús»: el menú «IM-Terra» desplegado, con sus submenús en el orden elegido (RF-15, RF-16)
                if (BarPage && _o.ShowMenuBar)
                {
                    var items = MenuEdit.BarTitles(_o, _barTitles);
                    float w = items.Max(t => g.MeasureString(t, f).Width) + 26;
                    float dx = Math.Max(left, Math.Min(ox, right - w)), dy = barRect.Bottom;
                    float row = Math.Min(lh, (foot - 4 - dy) / Math.Max(1, items.Count));
                    var box = new RectangleF(dx, dy, w, row * items.Count + 4);
                    using (var b = new SolidBrush(Color.FromArgb(44, 52, 62))) g.FillRectangle(b, box);
                    g.DrawRectangle(line, box.X, box.Y, box.Width, box.Height);
                    var sel = _barList.SelectedItem as string;
                    for (int i = 0; i < items.Count; i++)
                    {
                        var rr = new RectangleF(dx + 2, dy + 2 + i * row, w - 4, row);
                        if (items[i] == sel) using (var hb = new SolidBrush(Color.FromArgb(90, 74, 20))) g.FillRectangle(hb, rr);
                        g.DrawString(items[i], f, items[i] == sel ? accent : text, new RectangleF(rr.X + 4, rr.Y, rr.Width - 16, rr.Height));
                        g.DrawString("›", f, faint, rr.Right - 10, rr.Y);
                    }
                }
            }
            return false;
        }
    }
}
