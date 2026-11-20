using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace IMTerra.UI
{
    /// <summary>
    /// Pestaña "IM-Terra" en la cinta de opciones de AutoCAD.
    /// Iconos: fuente Font-GIS de Jean-Marc Viglino (https://github.com/Viglino/font-gis),
    /// iconos CC BY 4.0 y fuente SIL OFL 1.1 (ver Resources\font-gis-LICENSE*.md).
    /// </summary>
    public static class RibbonBuilder
    {
        const string TabId = "ITCP_TAB";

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
        static readonly List<Tuple<RibbonButton, Btn, Color[]>> _buttons = new List<Tuple<RibbonButton, Btn, Color[]>>();

        public static void Init()
        {
            LoadFont();
            if (ComponentManager.Ribbon != null) Build();
            else ComponentManager.ItemInitialized += OnItemInitialized;
            AcApp.SystemVariableChanged += (s, e) =>
            {
                // Al cambiar de espacio de trabajo la cinta se regenera; al cambiar de tema, los iconos
                if (e.Name.Equals("WSCURRENT", StringComparison.OrdinalIgnoreCase)) Build();
                else if (e.Name.Equals("COLORTHEME", StringComparison.OrdinalIgnoreCase)) RefreshIcons();
            };
        }

        /// <summary>
        /// Fuente de iconos: junto a la DLL (Location o CodeBase) o, si no está o no se puede abrir, la copia que va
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
                if (TryFont(Path.Combine(dir, "Resources", "font-gis.ttf"), tried)) return;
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

        static void OnItemInitialized(object sender, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon == null) return;
            ComponentManager.ItemInitialized -= OnItemInitialized;
            Build();
        }

        static void Build()
        {
            var rc = ComponentManager.Ribbon;
            if (rc == null || rc.Tabs.Any(t => t.Id == TabId)) return;
            _buttons.Clear();
            var tab = new RibbonTab { Title = "IM-Terra", Id = TabId };
            rc.Tabs.Add(tab);

            // Primero los botones grandes (principales); el resto, pequeños apilados en columnas de 3 con el texto a la derecha
            Panel(tab, "Puntos", Points, 3,
                B("Importar", "ITPUNIMP", 0xEB37, "Importar puntos de fichero de texto/CSV"),
                B("Exportar", "ITPUNEXP", 0xEA98, "Exportar puntos o vértices a fichero"),
                B("Insertar", "ITPUNINS", 0xEA1B, "Insertar puntos en pantalla"),
                B("Convertir", "ITPUNCONV", 0xEA02, "Convertir entidades en puntos"),
                B("Visibilidad", "ITPUNVIS", 0xEAC3, "Atributos visibles y altura"),
                B("Información", "ITPUNINFO", 0xEB1C, "Información de puntos"));

            Panel(tab, "Superficies", Surfaces, 3,
                B("Superficie actual", "ITSUPACT", 0xEB41, "Cargar .SUP, LandXML o malla (MDE, GeoTIFF, ASC) como superficie actual y, si se quiere, dibujarla"),
                B("Crear superficie", "ITSUPCREAR", 0xEAB8, "Triangular puntos y curvas de nivel"),
                B("Guardar .SUP", "ITSUPGUARDAR", 0xEAE1, "Guardar la superficie actual como .SUP de el programa de referencia"),
                B("Hallar contorno", "ITSUPCONTORNO", 0xEB41, "Dibujar el contorno (polilínea 3D) y las islas de la superficie actual"),
                B("Editar superficie", "ITSUPEDITAR", 0xEA6A, "Editar la superficie: invertir diagonal, insertar línea, borrar triángulos, líneas y vértices, incorporar puntos y roturas, cambiar cotas"),
                B("Dibujar superficie", "ITSUPDIB", 0xEB20, "Dibujar superficie actual"),
                B("Consultar cota", "ITSUPZ", 0xEB12, "Consultar cota"),
                B("Información", "ITSUPINFO", 0xEB13, "Información de la superficie"),
                B("Exportar", "ITSUPEXP", 0xEAE1, "Exportar LandXML / ASC"));

            Panel(tab, "Curvado", Contours, 4,
                B("Curvar", "ITCURVAR", 0xEA5C, "Curvas de nivel"),
                B("Etiquetar curvas", "ITETIQ", 0xEAC1, "Etiquetar curvas de nivel"),
                B("Borrar etiquetas", "ITBORRAETIQ", 0xEAC2, "Borrar etiquetas"),
                B("Situar cotas", "ITCOTAS", 0xEA83, "Cotas de terreno: puntos, rejilla, zonas llanas y pistas"));

            Panel(tab, "Perfiles", Profiles, 2,
                B("Longitudinal", "ITPERLON", 0xEB51, "Perfil longitudinal"),
                B("Transversales", "ITPERTRANS", 0xEB52, "Perfiles transversales"));

            Panel(tab, "Volúmenes", Surfaces, 1,
                B("Cubicación", "ITVOLUMEN", 0xEB41, "Desmonte y terraplén entre dos superficies: mallas (como el programa de referencia) o triangulación exacta, con mapa, zonas e informe"));

            Panel(tab, "Viales", Roads, 3,
                B("Seguir pista", "ITPISTA", 0xEA7B, "Marque puntos sobre la pista: traza el recorrido y dibuja ambos bordes"),
                B("Bordes de eje", "ITPISTABORDES", 0xEB6F, "Bordes a partir de ejes dibujados"),
                B("Detectar pistas", "ITPISTADETECTAR", 0xEA66, "Detección automática de pistas en una zona"));

            Panel(tab, "Infraestructuras", Infra, 2,
                B("Datos abiertos", "ITDATOSABIERTOS", 0xEA59, "Edificios y parcelas del Catastro y ejes de viales del IGN en una zona"),
                B("Árboles y zonas verdes", "ITVEGETACION", 0xEA5A, "Árboles (bloque en cada copa) y manchas de vegetación a partir del MDS de dron y la ortofoto"));

            Panel(tab, "Imágenes", Images, 2,
                B("Insertar imagen", "ITIMGINS", 0xEB6C, "Insertar imágenes con fichero de mundo / GeoTIFF; las que no lo tienen, una debajo de otra"),
                B("Situar por fichero de mundo", "ITIMGGEO", 0xEA68, "Situar imágenes ya enlazadas con su fichero de mundo (.tfw, .jgw, .pgw, .wld...), como GEOREFIMG"),
                B("Georreferenciar por puntos", "ITIMGREF", 0xEB1A, "Helmert 2D / afín con pares de puntos o líneas de referencia"),
                B("Líneas de referencia", "ITIMGLREF", 0xEA76, "Líneas imagen -> terreno"),
                B("Guardar fichero de mundo", "ITIMGMUNDO", 0xEB30, "Escribir el fichero de mundo de imágenes ya situadas (como WORLDOUT)"),
                B("Georreferencia automática", "ITIMGAUTO", 0xEB31, "Activar/desactivar: las imágenes enlazadas con los comandos de AutoCAD se sitúan solas con su fichero de mundo"));

            Panel(tab, "Presentación", Layouts, 2,
                B("Retícula", "ITRETICULA", 0xEB25, "Retícula de coordenadas sobre una ventana: clic dentro, paso y bordes (RETICULA)"),
                B("Escala cajetín", "ITAUTOESCALA", 0xEB01, "Escala del bloque AE_ESCALAS: clic dentro de la ventana o teclear la escala (AE)"),
                B("Borrar retícula", "ITBORRARETICULA", 0xEAEA, "Borrar la retícula de una ventana o toda la capa MARCO COORDENADAS (BORRARETICULA)"));

            Panel(tab, "Ayuda", Help, 1,
                B("Comandos", "ITAYUDA", 0xEAB5, "Lista de comandos"),
                B("Actualizar", "ITACTUALIZAR", 0xEA97, "Buscar e instalar una nueva versión de IM-Terra"));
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
                Orientation = large ? System.Windows.Controls.Orientation.Vertical : System.Windows.Controls.Orientation.Horizontal,
                // ^C^C como en los menús de AutoCAD: cancela lo que esté en curso (ZOOM, ENCUADRE...) antes de empezar
                CommandParameter = "\x03\x03_" + b.Cmd + " ",
                CommandHandler = new CommandHandler(),
                ToolTip = b.Tip + " (" + b.Cmd + ")",
                Id = "ITCP_" + b.Cmd
            };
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
