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
    /// </summary>
    public class MenuForm : Form
    {
        readonly MenuOptions _o;
        readonly IReadOnlyList<CommandTab> _tabs;
        readonly CheckBox _ribbon = new CheckBox { Text = "Mostrar IM-Terra en la cinta" };
        readonly CheckBox _bar = new CheckBox { Text = "Mostrar el menú «IM-Terra» en la barra de menús" };
        readonly CheckBox _menubar = new CheckBox { Text = "Mostrar la barra de menús del CAD (MENUBAR = 1)", AutoSize = true };
        readonly TreeView _tree = new TreeView { CheckBoxes = true, HideSelection = false };
        readonly Panel _preview = new Panel { BackColor = Previews.Background };
        readonly Label _err = new Label { ForeColor = Color.Firebrick };
        bool _refreshing;

        /// <summary>Opciones elegidas (tras Aceptar).</summary>
        public MenuOptions Result { get; private set; }

        /// <summary>El usuario pidió mostrar la barra de menús del CAD (RF-5).</summary>
        public bool ShowMenuBarVariable => _menubar.Visible && _menubar.Checked;

        /// <param name="options">Se trabaja sobre una copia: lo de fuera no cambia hasta Aceptar.</param>
        /// <param name="menubar">Valor de <c>MENUBAR</c> en el CAD (0: la barra de menús está oculta).</param>
        public MenuForm(MenuOptions options, IReadOnlyList<CommandTab> tabs, int menubar)
        {
            _o = AppSettings.Clone(options ?? new MenuOptions());
            _tabs = tabs;
            TraceUi.Setup(this, "Cinta y menú de IM-Terra", 820, 530);

            _ribbon.SetBounds(10, 8, 330, 22);
            _bar.SetBounds(10, 32, 330, 22);
            _menubar.Location = new Point(28, 58);
            _menubar.Visible = menubar == 0;
            Controls.Add(_ribbon); Controls.Add(_bar); Controls.Add(_menubar);

            _tree.SetBounds(10, 84, 330, 362);
            foreach (var t in _tabs)
            {
                var tn = new TreeNode(t.Title) { Tag = t };
                foreach (var p in t.Panels) tn.Nodes.Add(new TreeNode(p.Title) { Tag = p });
                _tree.Nodes.Add(tn);
            }
            Controls.Add(_tree);

            _preview.SetBounds(350, 8, 460, 438);
            _preview.Paint += (s, e) => PaintPreview(e.Graphics, _preview.ClientRectangle);
            Controls.Add(_preview);

            _err.SetBounds(10, 452, 800, 36); Controls.Add(_err);
            TraceUi.Btn(this, "Restablecer", 10, 494, 110, () => { MenuEdit.Reset(_o); Refresh2(); });
            var ok = TraceUi.Btn(this, "Aceptar", 620, 494, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 720, 494, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;

            _ribbon.CheckedChanged += (s, e) => { if (!_refreshing) SetRibbon(_ribbon.Checked); };
            _bar.CheckedChanged += (s, e) => { if (!_refreshing) SetMenuBar(_bar.Checked); };
            _tree.AfterCheck += (s, e) =>
            {
                if (_refreshing || e.Node == null) return;
                if (e.Node.Tag is CommandTab tab) SetTab(tab.Id, e.Node.Checked);
                else if (e.Node.Tag is CommandPanel panel) SetPanel(panel.Title, e.Node.Checked);
            };
            Refresh2();
            _tree.ExpandAll();
            if (_tree.Nodes.Count > 0) _tree.Nodes[0].EnsureVisible();
        }

        // Cambios (los usa también la sonda para simular las casillas)
        public void SetRibbon(bool show) { _o.ShowRibbon = show; Refresh2(); }
        public void SetMenuBar(bool show) { _o.ShowMenuBar = show; Refresh2(); }
        public void SetTab(string id, bool check) { MenuEdit.CheckTab(_o, _tabs.First(t => t.Id == id), check); Refresh2(); }
        public void SetPanel(string title, bool check)
        {
            var tab = _tabs.First(t => t.Panels.Any(p => p.Title == title));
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
                foreach (TreeNode tn in _tree.Nodes)
                {
                    var tab = (CommandTab)tn.Tag;
                    tn.Checked = MenuEdit.TabChecked(_o, tab);
                    foreach (TreeNode pn in tn.Nodes) pn.Checked = MenuEdit.PanelChecked(_o, tab, (CommandPanel)pn.Tag);
                }
            }
            finally { _refreshing = false; }
            _err.Text = MenuLayout.CanAccept(_o, _tabs) ? "" : MenuEdit.NothingVisible;
            _preview.Invalidate();
        }

        void Accept()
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
            using (var f = new Font("Segoe UI", 7.5f))
            using (var fb = new Font("Segoe UI", 7.5f, FontStyle.Bold))
            using (var text = new SolidBrush(Color.Gainsboro))
            using (var faint = new SolidBrush(Color.FromArgb(120, 134, 148)))
            using (var accent = new SolidBrush(Color.Gold))
            using (var line = new Pen(Color.FromArgb(90, 104, 118)))
            {
                // Barra de menús
                var barRect = new Rectangle(r.Left + 6, r.Top + 6, r.Width - 12, 20);
                using (var b = new SolidBrush(Color.FromArgb(52, 61, 72))) g.FillRectangle(b, barRect);
                float x = barRect.Left + 6;
                foreach (var m in new[] { "Archivo", "Edición", "Ver", "Insertar", "Formato", "Herramientas", "Dibujo", "…" })
                {
                    g.DrawString(m, f, faint, x, barRect.Top + 3);
                    x += g.MeasureString(m, f).Width + 6;
                }
                if (_o.ShowMenuBar)
                {
                    var w = g.MeasureString("IM-Terra", fb).Width + 8;
                    var mr = new RectangleF(x, barRect.Top + 2, w, barRect.Height - 4);
                    using (var b = new SolidBrush(Color.FromArgb(90, 74, 20))) g.FillRectangle(b, mr);
                    g.DrawString("IM-Terra", fb, accent, x + 4, barRect.Top + 3);
                }
                g.DrawString(_o.ShowMenuBar ? "Barra de menús: con «IM-Terra»" : "Barra de menús: sin «IM-Terra»", f, text, r.Left + 6, barRect.Bottom + 2);

                // Cinta
                float top = barRect.Bottom + 20, bottom = r.Bottom - 34;
                if (!_o.ShowRibbon || visible.Count == 0)
                    g.DrawString(_o.ShowRibbon ? "Cinta: ninguna pestaña de IM-Terra a la vista" : "Cinta: IM-Terra no se muestra", f, text, r.Left + 6, top);
                else
                {
                    float band = Math.Min(56, (bottom - top) / visible.Count);
                    foreach (var t in visible)
                    {
                        var tabW = g.MeasureString(t.Title, fb).Width + 10;
                        using (var b = new SolidBrush(Color.FromArgb(60, 70, 82))) g.FillRectangle(b, r.Left + 6, top, tabW, 15);
                        g.DrawString(t.Title, fb, accent, r.Left + 10, top + 1);
                        float px = r.Left + 6, py = top + 17, h = 15;
                        foreach (var p in t.Panels)
                        {
                            float pw = g.MeasureString(p.Title, f).Width + 8;
                            if (px + pw > r.Right - 6) { px = r.Left + 6; py += h + 2; }
                            if (py + h > top + band - 2) break;
                            g.DrawRectangle(line, px, py, pw, h);
                            g.DrawString(p.Title, f, text, px + 4, py + 1);
                            px += pw + 4;
                        }
                        top += band;
                    }
                }

                // Pie
                int panels = visible.Sum(t => t.Panels.Count), all = _tabs.Sum(t => t.Panels.Count);
                var hidden = _tabs.Where(t => visible.All(v => v.Id != t.Id)).Select(t => t.Title).ToList();
                g.DrawLine(line, r.Left + 6, r.Bottom - 32, r.Right - 6, r.Bottom - 32);
                g.DrawString(visible.Count + " de " + _tabs.Count + " pestañas y " + panels + " de " + all + " paneles a la vista", f, text, r.Left + 6, r.Bottom - 29);
                if (hidden.Count > 0)
                    g.DrawString("Ocultas: " + string.Join(", ", hidden), f, faint, new RectangleF(r.Left + 6, r.Bottom - 16, r.Width - 12, 14));
            }
        }
    }
}
