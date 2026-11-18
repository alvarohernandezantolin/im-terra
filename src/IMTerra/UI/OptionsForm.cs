using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace IMTerra.UI
{
    /// <summary>
    /// Diálogo de opciones: cabecera con el título y la explicación, índice de secciones a la izquierda,
    /// opciones agrupadas en el centro, vista previa en vivo a la derecha (si la hay) y, abajo, la ayuda
    /// de la opción bajo el ratón.
    /// </summary>
    public class OptionsForm : Form
    {
        static readonly Color Soft = Color.FromArgb(0xF3, 0xF6, 0xF9);
        static readonly Color Line = Color.FromArgb(0xD0, 0xD7, 0xDE);
        static readonly Color Muted = Color.FromArgb(0x55, 0x5F, 0x6B);
        static readonly Color Ink = Color.FromArgb(0x1F, 0x2A, 0x37);
        static readonly Color Accent = Color.FromArgb(0x0B, 0x6F, 0xB8);

        readonly object _options;
        readonly SettingsPanel _panel = new SettingsPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        readonly Label _hintTitle = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 9f), Margin = new Padding(0, 0, 0, 2) };
        readonly Label _hintText = new Label { AutoSize = false, Dock = DockStyle.Fill, ForeColor = Muted, Margin = new Padding(0) };
        readonly ListBox _nav;
        readonly Panel _preview;
        readonly Action<Graphics, Rectangle, object> _draw;

        public OptionsForm(string title, object options, string help = null)
        {
            _options = options;
            help = help ?? "";
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            ShowIcon = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);
            BackColor = SystemColors.Window;
            Previews.Reset();
            _draw = Previews.For(options.GetType());

            _panel.Bind(options);
            _panel.HintChanged += ShowHint;
            _panel.ValueChanged += (s, e) => _preview?.Invalidate();

            // Cabecera
            var header = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(16, 12, 16, 10), BackColor = Soft };
            header.Controls.Add(new Label { Text = title, AutoSize = true, Font = new Font("Segoe UI Semibold", 12.5f), ForeColor = Ink });
            bool nav = _panel.SectionNames.Count >= 4;
            int navW = nav ? 170 : 0, prevW = _draw != null ? 330 : 0;
            int width = navW + 470 + prevW;
            if (help.Length > 0) // el texto se parte en líneas al ancho del diálogo
                header.Controls.Add(new Label { Text = help, AutoSize = true, MaximumSize = new Size(width - 40, 0), ForeColor = Muted, Margin = new Padding(1, 4, 3, 0) });

            // Cuerpo: índice | opciones | vista previa
            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = new Padding(0) };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, navW));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, prevW));
            if (nav)
            {
                _nav = new ListBox
                {
                    Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 30,
                    BackColor = Soft, IntegralHeight = false, Margin = new Padding(0, 0, 0, 0)
                };
                _nav.Items.AddRange(_panel.SectionNames.Cast<object>().ToArray());
                _nav.DrawItem += DrawNavItem;
                _nav.SelectedIndexChanged += (s, e) => _panel.ScrollToSection(_nav.SelectedIndex);
                body.Controls.Add(_nav, 0, 0);
            }
            body.Controls.Add(_panel, 1, 0);
            if (_draw != null)
            {
                var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(4, 10, 12, 8), Margin = new Padding(0) };
                right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                right.Controls.Add(new Label { Text = "Vista previa", AutoSize = true, Font = new Font("Segoe UI Semibold", 9f), ForeColor = Muted, Margin = new Padding(0, 0, 0, 4) }, 0, 0);
                _preview = new PreviewBox { Dock = DockStyle.Fill, Margin = new Padding(0) };
                _preview.Paint += (s, e) =>
                {
                    try { _draw(e.Graphics, _preview.ClientRectangle, _options); }
                    catch (Exception ex) { e.Graphics.DrawString(ex.Message, Font, Brushes.White, 8, 8); }
                };
                right.Controls.Add(_preview, 0, 1);
                body.Controls.Add(right, 2, 0);
            }

            // Ayuda contextual
            var hint = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 62, ColumnCount = 2, RowCount = 2, Padding = new Padding(16, 8, 16, 4), BackColor = Soft };
            hint.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 26));
            hint.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            hint.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            hint.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var icon = new Label
            {
                Text = "i", Size = new Size(18, 18), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, BackColor = Accent,
                Font = new Font("Georgia", 9f, FontStyle.Bold | FontStyle.Italic), Margin = new Padding(0, 1, 0, 0)
            };
            hint.Controls.Add(icon, 0, 0);
            hint.SetRowSpan(icon, 2);
            hint.Controls.Add(_hintTitle, 1, 0);
            hint.Controls.Add(_hintText, 1, 1);

            // Botones
            var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 48, ColumnCount = 4, Padding = new Padding(12, 8, 12, 8), BackColor = Soft };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var reset = new Button { Text = "Valores por defecto", AutoSize = true, Height = 28 };
            reset.Click += (s, e) => ResetDefaults();
            var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Size = new Size(96, 28) };
            var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Size = new Size(96, 28) };
            bottom.Controls.Add(reset, 0, 0);
            bottom.Controls.Add(ok, 2, 0);
            bottom.Controls.Add(cancel, 3, 0);
            AcceptButton = ok;
            CancelButton = cancel;

            // Orden de acoplamiento: lo último añadido se acopla primero
            Controls.Add(body);
            Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Line });
            Controls.Add(header);
            Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Line });
            Controls.Add(hint);
            Controls.Add(bottom);

            int height = _panel.PreferredContentHeight + header.PreferredSize.Height + 62 + 48 + 8;
            ClientSize = new Size(width, Math.Min(700, Math.Max(_draw != null ? 540 : 340, height)));
            // Sin espacio la columna de opciones quedaría aplastada entre el índice y la vista previa
            MinimumSize = SizeFromClientSize(new Size(width - 60, 420));
            ShowHint(null, null);
        }

        void ShowHint(string title, string text)
        {
            if (string.IsNullOrEmpty(title))
            {
                _hintTitle.Text = "Ayuda";
                _hintText.Text = "Pase el ratón sobre una opción para ver su explicación.";
            }
            else
            {
                _hintTitle.Text = title;
                _hintText.Text = text ?? "";
            }
        }

        void DrawNavItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sel ? Color.FromArgb(0xDD, 0xEB, 0xF7) : Soft)) e.Graphics.FillRectangle(b, e.Bounds);
            if (sel)
                using (var b = new SolidBrush(Accent)) e.Graphics.FillRectangle(b, e.Bounds.X, e.Bounds.Y + 5, 3, e.Bounds.Height - 10);
            TextRenderer.DrawText(e.Graphics, (string)_nav.Items[e.Index], Font,
                new Rectangle(e.Bounds.X + 14, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height), Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        void ResetDefaults()
        {
            var def = Activator.CreateInstance(_options.GetType());
            foreach (var p in _options.GetType().GetProperties().Where(p => p.CanRead && p.CanWrite))
                p.SetValue(_options, p.GetValue(def));
            _panel.Bind(_options);
            _preview?.Invalidate();
        }

        /// <summary>Panel con doble búfer para que la vista previa no parpadee.</summary>
        sealed class PreviewBox : Panel
        {
            public PreviewBox()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                BackColor = Previews.Background;
            }
        }

        /// <summary>Muestra el diálogo sobre una copia; si se acepta, devuelve la copia modificada.</summary>
        public static bool Edit<T>(string title, ref T options, string help = null)
        {
            var copy = AppSettings.Clone(options);
            using (var f = new OptionsForm(title, copy, help))
            {
                if (Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(null, f, false) != DialogResult.OK) return false;
            }
            options = copy;
            return true;
        }
    }
}
