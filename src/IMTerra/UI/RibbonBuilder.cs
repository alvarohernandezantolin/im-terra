using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Windows;
using IMTerra.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace IMTerra.UI
{
    /// <summary>
    /// Pestañas de IM-Terra en la cinta de opciones (spec 065): una por cada pestaña de <see cref="CommandTable.Tabs"/> que
    /// <c>ITMENU</c> deje a la vista, con sus paneles visibles (<see cref="MenuLayout.VisibleTabs"/>). El mismo código sirve a
    /// AutoCAD y a BricsCAD.
    /// Iconos: fuente Font-GIS de Jean-Marc Viglino (https://github.com/Viglino/font-gis),
    /// iconos CC BY 4.0 y fuente SIL OFL 1.1 (ver Resources\font-gis-LICENSE*.md).
    /// </summary>
    public static class RibbonBuilder
    {
        /// <summary>Prefijo de los <c>Id</c> de las pestañas de IM-Terra (<c>ITCP_TAB</c>, <c>ITCP_TAB_SUP</c>…).</summary>
        const string TabPrefix = "ITCP_TAB";

        // Colores por panel: tema oscuro / tema claro
        static readonly Color[] Points = { C(0x81, 0xC7, 0x84), C(0x2E, 0x7D, 0x32) };
        static readonly Color[] Surfaces = { C(0xD7, 0xB8, 0x99), C(0x6D, 0x4C, 0x41) };
        static readonly Color[] Contours = { C(0x4D, 0xD0, 0xE1), C(0x00, 0x83, 0x8F) };
        static readonly Color[] Profiles = { C(0x64, 0xB5, 0xF6), C(0x15, 0x65, 0xC0) };
        static readonly Color[] Images = { C(0xCE, 0x93, 0xD8), C(0x7B, 0x1F, 0xA2) };
        static readonly Color[] Roads = { C(0xFF, 0xB7, 0x4D), C(0xE6, 0x51, 0x00) };
        static readonly Color[] Infra = { C(0xA5, 0xD6, 0xA7), C(0x38, 0x8E, 0x3C) };
        static readonly Color[] Layouts = { C(0xF4, 0x8F, 0xB1), C(0xAD, 0x14, 0x57) };
        static readonly Color[] Help = { C(0xB0, 0xBE, 0xC5), C(0x45, 0x5A, 0x64) };

        static Color C(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

        static GlyphTypeface _font;
        /// <summary>Pestañas y paneles de la última construcción; si no cambian, <see cref="Build"/> no rehace nada.</summary>
        static string _built;
        static readonly List<Tuple<RibbonButton, Btn, Color[]>> _buttons = new List<Tuple<RibbonButton, Btn, Color[]>>();

        public static void Init()
        {
            LoadFont();
            RibbonHost.WhenReady(Build);
            AcApp.SystemVariableChanged += (s, e) =>
            {
                // Al cambiar de espacio de trabajo la cinta se regenera; al cambiar de tema, los iconos
                if (e.Name.Equals("WSCURRENT", StringComparison.OrdinalIgnoreCase)) Build();
                else if (e.Name.Equals("COLORTHEME", StringComparison.OrdinalIgnoreCase)) RefreshIcons();
            };
        }

        /// <summary>Para las sondas: órdenes de la cinta cuyo glifo no está en Font-GIS (saldrían con iniciales); null si no hay fuente.</summary>
        internal static List<string> MissingGlyphs()
        {
            if (_font == null) LoadFont();
            if (_font == null) return null;
            return CommandTable.Panels.SelectMany(p => p.Buttons).Where(b => !_font.CharacterToGlyphMap.ContainsKey(b.Glyph)).Select(b => b.Cmd).Distinct().ToList();
        }

        /// <summary>
        /// Fuente de iconos: junto a la DLL (Location o CodeBase; en Contents si la DLL está en Contents\2025 o Contents\2027)
        /// o, si no está o no se puede abrir, la copia que va
        /// dentro de la propia DLL extraída a %LOCALAPPDATA%\IMTerra. Si nada funciona se avisa del motivo.
        /// </summary>
        static void LoadFont()
        {
            var asm = Assembly.GetExecutingAssembly();
            var tried = new List<string>();
            var dirs = new List<string>();
            try { dirs.Add(Path.GetDirectoryName(asm.Location)); } catch { }
            try { dirs.Add(Path.GetDirectoryName(new Uri(asm.CodeBase).LocalPath)); } catch { }
            foreach (var dir in dirs.Where(d => !string.IsNullOrEmpty(d)).Distinct())
            {
                string font = PackagePaths.FindUp(dir, Path.Combine("Resources", "font-gis.ttf")) ?? Path.Combine(dir, "Resources", "font-gis.ttf");
                if (TryFont(font, tried)) return;
            }
            try
            {
                string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IMTerra", "font-gis.ttf");
                using (var s = asm.GetManifestResourceStream("IMTerra.font-gis.ttf"))
                    if (s != null)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(local));
                        if (!File.Exists(local) || new FileInfo(local).Length != s.Length)
                            using (var f = File.Create(local)) s.CopyTo(f);
                        if (TryFont(local, tried)) return;
                    }
            }
            catch (Exception ex) { tried.Add("copia interna: " + ex.Message); }
            try { Cad.CadUtil.Msg("IM-Terra: no se pudo cargar la fuente de iconos (" + string.Join("; ", tried) + "); se muestran iniciales."); } catch { }
        }

        static bool TryFont(string path, List<string> tried)
        {
            try
            {
                if (!File.Exists(path)) { tried.Add(path + " no existe"); return false; }
                var gt = new GlyphTypeface(new Uri(path));
                if (gt.GlyphCount == 0) { tried.Add(path + " sin glifos"); return false; }
                _font = gt;
                return true;
            }
            catch (Exception ex) { tried.Add(path + ": " + ex.Message); return false; }
        }

        /// <summary>Pestañas y paneles que deben verse en la cinta según la configuración (spec 065; también para las sondas).</summary>
        internal static IReadOnlyList<CommandTab> Planned()
            => MenuLayout.VisibleTabs(AppSettings.Current.Menu, CommandTable.Tabs);

        /// <summary>Huella de una lista de pestañas: sus Id y los títulos de sus paneles, en orden.</summary>
        static string Signature(IEnumerable<CommandTab> tabs)
            => string.Join("|", tabs.Select(t => t.Id + ":" + string.Join(",", t.Panels.Select(p => p.Title))));

        /// <summary>
        /// Pone en la cinta las pestañas de <see cref="Planned"/> (RF-1, RF-6, RF-9). Idempotente: si ya están las mismas
        /// pestañas con los mismos paneles no hace nada (BricsCAD lo llama en cada inactividad); si faltan, porque el CAD
        /// reconstruyó la cinta, o cambió la configuración (<c>ITMENU</c>), quita las de IM-Terra y las vuelve a crear.
        /// </summary>
        internal static void Build()
        {
            var rc = ComponentManager.Ribbon;
            if (rc == null) return;
            var plan = Planned();
            string want = Signature(plan);
            var mine = rc.Tabs.Where(t => t.Id != null && t.Id.StartsWith(TabPrefix, StringComparison.Ordinal)).ToList();
            if (_built == want && mine.Select(t => t.Id).SequenceEqual(plan.Select(t => t.Id))) return;

            foreach (var t in mine) rc.Tabs.Remove(t);
            _buttons.Clear();
            // La tabla de botones es única (IMTerra.Core.CommandTable) y la comparte el menú de la barra.
            // Primero los botones grandes (principales); el resto, pequeños apilados en columnas de 3 con el texto a la derecha
            foreach (var ct in plan)
            {
                var tab = new RibbonTab { Title = ct.Title, Id = ct.Id };
                rc.Tabs.Add(tab);
                foreach (var p in ct.Panels)
                    Panel(tab, p.Title, PanelColors(p.Title), p.Large,
                        p.Buttons.Select(b => B(b.Text, b.Cmd, b.Glyph, b.Tip)).ToArray());
            }
            _built = want;
        }

        static Color[] PanelColors(string title)
        {
            switch (title)
            {
                case "Puntos": return Points;
                case "Superficies": return Surfaces;
                case "Curvado": return Contours;
                case "Perfiles": return Profiles;
                case "Volúmenes": return Surfaces;
                case "Viales": return Roads;
                case "Infraestructuras": return Infra;
                case "Imágenes": return Images;
                case "Presentación": return Layouts;
                default: return Help;
            }
        }

        sealed class Btn { public string Text, Cmd, Tip; public int Glyph; }

        static Btn B(string text, string cmd, int glyph, string tip) => new Btn { Text = text, Cmd = cmd, Glyph = glyph, Tip = tip };

        static bool DarkTheme
        {
            get
            {
                try { return Convert.ToInt32(AcApp.GetSystemVariable("COLORTHEME")) == 0; }
                catch { return true; }
            }
        }

        static void Panel(RibbonTab tab, string title, Color[] colors, int large, params Btn[] buttons)
        {
            var src = new RibbonPanelSource { Title = title };
            var panel = new RibbonPanel { Source = src };
            tab.Panels.Add(panel);
            var color = colors[DarkTheme ? 0 : 1];
            for (int i = 0; i < large && i < buttons.Length; i++) src.Items.Add(Button(buttons[i], colors, color, true));
            // Pequeños: una columna (RibbonRowPanel) por cada 3, uno debajo de otro
            for (int i = large; i < buttons.Length; i += 3)
            {
                var col = new RibbonRowPanel();
                for (int k = i; k < Math.Min(i + 3, buttons.Length); k++)
                {
                    if (k > i) col.Items.Add(new RibbonRowBreak());
                    col.Items.Add(Button(buttons[k], colors, color, false));
                }
                src.Items.Add(col);
            }
        }

        static RibbonButton Button(Btn b, Color[] colors, Color color, bool large)
        {
            // En grande, los textos de dos o más palabras se parten en dos líneas para no ensanchar el botón
            string text = b.Text;
            if (large)
            {
                int sp = text.IndexOf(' ');
                if (sp > 0) text = text.Substring(0, sp) + Environment.NewLine + text.Substring(sp + 1);
            }
            var rb = new RibbonButton
            {
                Text = text,
                ShowText = true,
                ShowImage = true,
                Image = Icon(b, color, 16),
                LargeImage = Icon(b, color, 32),
                Size = large ? RibbonItemSize.Large : RibbonItemSize.Standard,
                // ^C^C como en los menús de AutoCAD: cancela lo que esté en curso (ZOOM, ENCUADRE...) antes de empezar
                CommandParameter = "\x03\x03_" + b.Cmd + " ",
                CommandHandler = new CommandHandler(),
                ToolTip = b.Tip + " (" + b.Cmd + ")",
                Id = "ITCP_" + b.Cmd
            };
            RibbonHost.Prepare(rb, large);
            _buttons.Add(Tuple.Create(rb, b, colors));
            return rb;
        }

        static void RefreshIcons()
        {
            int k = DarkTheme ? 0 : 1;
            foreach (var t in _buttons)
            {
                t.Item1.Image = Icon(t.Item2, t.Item3[k], 16);
                t.Item1.LargeImage = Icon(t.Item2, t.Item3[k], 32);
            }
        }

        /// <summary>Icono a partir del glifo de Font-GIS (centrado y escalado al cuadro).</summary>
        static ImageSource Icon(Btn b, Color color, int size)
        {
            var dv = new DrawingVisual();
            var brush = new SolidColorBrush(color);
            using (var dc = dv.RenderOpen())
            {
                if (_font != null && _font.CharacterToGlyphMap.TryGetValue(b.Glyph, out ushort gi))
                {
                    var geo = _font.GetGlyphOutline(gi, 100, 100);
                    var r = geo.Bounds;
                    if (!r.IsEmpty && r.Width > 0 && r.Height > 0)
                    {
                        double s = size * 0.9 / Math.Max(r.Width, r.Height);
                        var tg = new TransformGroup();
                        tg.Children.Add(new TranslateTransform(-r.X - r.Width / 2, -r.Y - r.Height / 2));
                        tg.Children.Add(new ScaleTransform(s, s));
                        tg.Children.Add(new TranslateTransform(size / 2.0, size / 2.0));
                        dc.PushTransform(tg);
                        dc.DrawGeometry(brush, null, geo);
                        dc.Pop();
                    }
                }
                else
                {
                    // Sin la fuente: iniciales del comando
                    var ft = new FormattedText(b.Text.Substring(0, Math.Min(2, b.Text.Length)), System.Globalization.CultureInfo.InvariantCulture,
                        System.Windows.FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), size * 0.5, brush);
                    dc.DrawText(ft, new System.Windows.Point((size - ft.Width) / 2, (size - ft.Height) / 2));
                }
            }
            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            return bmp;
        }

        sealed class CommandHandler : System.Windows.Input.ICommand
        {
            public event EventHandler CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object parameter) => true;

            public void Execute(object parameter)
            {
                if (parameter is RibbonButton rb && rb.CommandParameter is string cmd)
                {
                    var doc = AcApp.DocumentManager.MdiActiveDocument;
                    doc?.SendStringToExecute(cmd, true, false, true);
                }
            }
        }
    }
}
