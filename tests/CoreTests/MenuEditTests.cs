using System;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>
        /// Spec 065, T5.1 (RF-4, RF-6, RF-7, RF-8): los cambios de <c>-ITMENU</c> sobre <see cref="MenuOptions"/>. Cinta y barra
        /// sí/no, pestañas por <c>Id</c> o por título, paneles por título, restablecer, nombres desconocidos y la regla «no se
        /// puede ocultar todo», que deja las opciones como estaban.
        /// </summary>
        static void TestMenuEdit()
        {
            var tabs = CommandTable.Tabs;
            var o = new MenuOptions();

            // Pestañas: por Id, por el final del Id, por título completo o sin «IM-Terra »; sin distinguir mayúsculas
            Check(MenuEdit.FindTab(tabs, "ITCP_TAB_VOL")?.Id == "ITCP_TAB_VOL", "pestaña por Id");
            Check(MenuEdit.FindTab(tabs, "vol")?.Id == "ITCP_TAB_VOL", "pestaña por el final del Id");
            Check(MenuEdit.FindTab(tabs, "IM-Terra Hojas")?.Id == "ITCP_TAB_HOJAS", "pestaña por título");
            Check(MenuEdit.FindTab(tabs, "perfiles y volúmenes")?.Id == "ITCP_TAB_VOL", "pestaña por título sin «IM-Terra »");
            Check(MenuEdit.FindTab(tabs, "IM-Terra")?.Id == "ITCP_TAB", "la primera pestaña por su título");
            Check(MenuEdit.FindTab(tabs, "No existe") == null, "pestaña desconocida");
            Check(MenuEdit.FindPanel(tabs, "mallas")?.Title == "Mallas", "panel por título");
            Check(MenuEdit.FindPanel(tabs, "No existe") == null, "panel desconocido");

            // Pestaña y panel: ocultar y volver a mostrar
            Check(MenuEdit.SetTab(o, "vol", false, tabs) == null, "ocultar una pestaña");
            Check(o.HiddenTabs.SequenceEqual(new[] { "ITCP_TAB_VOL" }), "se guarda su Id: " + string.Join(",", o.HiddenTabs));
            Check(MenuEdit.SetTab(o, "ITCP_TAB_VOL", false, tabs) == null && o.HiddenTabs.Count == 1, "ocultarla dos veces no la repite");
            Check(MenuLayout.VisibleTabs(o, tabs).All(t => t.Id != "ITCP_TAB_VOL"), "la pestaña oculta no se construye");
            Check(MenuEdit.SetTab(o, "itcp_tab_vol", true, tabs) == null && o.HiddenTabs.Count == 0, "volver a mostrarla");
            Check(MenuEdit.SetPanel(o, "mallas", false, tabs) == null && o.HiddenPanels.SequenceEqual(new[] { "Mallas" }), "ocultar un panel guarda su título");
            Check(MenuLayout.VisibleTabs(o, tabs).First(t => t.Id == "ITCP_TAB_SUP").Panels.All(p => p.Title != "Mallas"), "el panel oculto no se construye");
            Check(MenuEdit.SetPanel(o, "MALLAS", true, tabs) == null && o.HiddenPanels.Count == 0, "volver a mostrarlo");

            // Nombres desconocidos: mensaje con la lista y sin cambios
            string e = MenuEdit.SetTab(o, "No existe", false, tabs);
            Check(e != null && e.Contains("ITCP_TAB_VOL") && o.HiddenTabs.Count == 0, "pestaña desconocida: " + e);
            e = MenuEdit.SetPanel(o, "No existe", false, tabs);
            Check(e != null && e.Contains("Mallas") && o.HiddenPanels.Count == 0, "panel desconocido: " + e);

            // Cinta y barra
            Check(MenuEdit.SetRibbon(o, false, tabs) == null && !o.ShowRibbon && o.ShowMenuBar, "ocultar la cinta con la barra a la vista");
            Check(MenuLayout.VisibleTabs(o, tabs).Count == 0, "sin cinta no se construye ninguna pestaña");

            // RF-8: ocultar también la barra no se permite; el mensaje lo explica y nada cambia
            e = MenuEdit.SetMenuBar(o, false, tabs);
            Check(e != null && e.Contains("ITAYUDA"), "no se puede ocultar todo: " + e);
            Check(!o.ShowRibbon && o.ShowMenuBar, "tras el rechazo las opciones siguen igual");
            Check(MenuEdit.SetRibbon(o, true, tabs) == null && MenuEdit.SetMenuBar(o, false, tabs) == null && o.ShowRibbon && !o.ShowMenuBar,
                  "con la cinta a la vista sí se puede quitar la barra");

            // RF-8 también al ocultar la última pestaña o el último panel visible con la barra oculta
            foreach (var t in tabs.Skip(1)) Check(MenuEdit.SetTab(o, t.Id, false, tabs) == null, "ocultar " + t.Id);
            e = MenuEdit.SetTab(o, tabs[0].Id, false, tabs);
            Check(e != null && !o.HiddenTabs.Contains(tabs[0].Id), "no se puede ocultar la última pestaña sin barra: " + e);
            foreach (var p in tabs[0].Panels.Skip(1)) Check(MenuEdit.SetPanel(o, p.Title, false, tabs) == null, "ocultar " + p.Title);
            e = MenuEdit.SetPanel(o, tabs[0].Panels[0].Title, false, tabs);
            Check(e != null && !o.HiddenPanels.Contains(tabs[0].Panels[0].Title), "no se puede ocultar el último panel sin barra: " + e);

            // Restablecer: los valores por defecto (D-2)
            MenuEdit.Reset(o);
            Check(o.ShowRibbon && o.ShowMenuBar && o.HiddenTabs.Count == 0 && o.HiddenPanels.Count == 0, "restablecer");

            // Resumen para la línea de órdenes y la sonda
            MenuEdit.SetPanel(o, "Mallas", false, tabs);
            string s = MenuEdit.Describe(o, tabs);
            Check(s.Contains("Cinta: sí") && s.Contains("Barra de menús: sí") && s.Contains("Mallas") && s.Contains("IM-Terra Hojas"), "resumen: " + s);

            // Diálogo de -ITMENU con respuestas escritas: ocultar la pestaña de hojas y el panel de mallas, intentar ocultarlo
            // todo (se rechaza), Intro en una pregunta (valor por defecto) y salir
            o = new MenuOptions();
            var said = new System.Collections.Generic.List<string>();
            bool changed = MenuEdit.CommandLine(o, tabs, Script("Pestana", "No", "Panel", "No", "Cinta", "No", "Barra", "No", "Barra", "", "Salir"),
                                                Texts("hojas", "Mallas"), said.Add);
            Check(changed, "el diálogo dice que hubo cambios");
            Check(o.HiddenTabs.SequenceEqual(new[] { "ITCP_TAB_HOJAS" }) && o.HiddenPanels.SequenceEqual(new[] { "Mallas" }), "pestaña y panel ocultos");
            Check(o.ShowRibbon == false && o.ShowMenuBar, "cinta oculta y barra a la vista (la segunda vez, Intro deja «Si»)");
            Check(said.Any(x => x == MenuEdit.NothingVisible), "se explicó el rechazo de RF-8");

            // Sin cambios, cancelar, «?» y un nombre que no existe
            o = new MenuOptions();
            said.Clear();
            changed = MenuEdit.CommandLine(o, tabs, Script("Pestana", "Panel", "Pestana", null), Texts("?", "No existe", ""), said.Add);
            Check(!changed && o.HiddenTabs.Count == 0 && o.HiddenPanels.Count == 0, "sin cambios");
            Check(said.Any(x => x.Contains("ITCP_TAB_SEC")), "«?» lista las pestañas");
            Check(said.Any(x => x.StartsWith("No hay ningún panel", StringComparison.Ordinal)), "panel desconocido avisado");

            // Restablecer
            o = new MenuOptions { ShowMenuBar = false };
            o.HiddenPanels.Add("Mallas");
            changed = MenuEdit.CommandLine(o, tabs, Script("Restablecer", "Salir"), Texts(), said.Add);
            Check(changed && o.ShowMenuBar && o.HiddenPanels.Count == 0, "restablecer desde el diálogo");
        }

        /// <summary>
        /// Spec 065, T5.2 (RF-4, RF-11): las casillas del cuadro de <c>ITMENU</c>. Desmarcar una pestaña la oculta y sus paneles salen
        /// desmarcados sin perder cuáles estaban ocultos; marcarla los vuelve a mostrar (todos, si estaban todos ocultos); marcar un
        /// panel de una pestaña oculta la muestra. Las casillas no rechazan nada: RF-8 se comprueba al aceptar.
        /// </summary>
        static void TestMenuChecks()
        {
            var tabs = CommandTable.Tabs;
            var sup = tabs.First(t => t.Id == "ITCP_TAB_SUP");
            var mallas = sup.Panels.First(p => p.Title == "Mallas");
            var curvas = sup.Panels.First(p => p.Title == "Curvas");
            var o = new MenuOptions();
            Check(MenuEdit.TabChecked(o, sup) && MenuEdit.PanelChecked(o, sup, mallas), "por defecto todo marcado");

            MenuEdit.CheckPanel(o, sup, mallas, false);
            Check(MenuEdit.TabChecked(o, sup) && !MenuEdit.PanelChecked(o, sup, mallas) && MenuEdit.PanelChecked(o, sup, curvas), "panel desmarcado");
            MenuEdit.CheckTab(o, sup, false);
            Check(!MenuEdit.TabChecked(o, sup) && sup.Panels.All(p => !MenuEdit.PanelChecked(o, sup, p)), "pestaña desmarcada: sus paneles salen desmarcados");
            Check(o.HiddenPanels.SequenceEqual(new[] { "Mallas" }), "y no se pierde cuál estaba oculto: " + string.Join(",", o.HiddenPanels));
            MenuEdit.CheckTab(o, sup, true);
            Check(MenuEdit.TabChecked(o, sup) && !MenuEdit.PanelChecked(o, sup, mallas) && MenuEdit.PanelChecked(o, sup, curvas), "al volver a marcarla, todo como antes");

            // Marcar un panel de una pestaña oculta muestra la pestaña
            MenuEdit.CheckTab(o, sup, false);
            MenuEdit.CheckPanel(o, sup, mallas, true);
            Check(MenuEdit.TabChecked(o, sup) && MenuEdit.PanelChecked(o, sup, mallas), "marcar un panel muestra su pestaña");
            Check(MenuLayout.VisibleTabs(o, tabs).Any(t => t.Id == sup.Id), "y se construye");

            // Pestaña con todos sus paneles ocultos: al marcarla salen todos
            foreach (var p in sup.Panels) MenuEdit.CheckPanel(o, sup, p, false);
            MenuEdit.CheckTab(o, sup, false);
            MenuEdit.CheckTab(o, sup, true);
            Check(sup.Panels.All(p => MenuEdit.PanelChecked(o, sup, p)), "pestaña sin paneles: al marcarla salen todos");

            // Las casillas no rechazan: se puede dejar todo desmarcado, y es CanAccept quien lo impide al aceptar (RF-8)
            o.ShowMenuBar = false;
            foreach (var t in tabs) MenuEdit.CheckTab(o, t, false);
            Check(o.HiddenTabs.Count == tabs.Count && !MenuLayout.CanAccept(o, tabs), "todo desmarcado: no se puede aceptar");
        }

        /// <summary>Spec 065, T5.3: botón de <c>ITMENU</c> en el panel «Ayuda» de la pestaña «IM-Terra», detrás de <c>ITAYUDA</c>.</summary>
        static void TestMenuButton()
        {
            var ayuda = CommandTable.Tabs.First(t => t.Id == "ITCP_TAB").Panels.First(p => p.Title == "Ayuda");
            var cmds = ayuda.Buttons.Select(b => b.Cmd).ToList();
            int i = cmds.IndexOf("ITMENU");
            Check(i > cmds.IndexOf("ITAYUDA") && cmds.IndexOf("ITAYUDA") >= 0, "ITMENU en «Ayuda», detrás de ITAYUDA: " + string.Join(", ", cmds));
            if (i >= 0)
            {
                var b = ayuda.Buttons[i];
                Check(b.Glyph == 0xEA94 && b.Text == "Cinta y menú" && b.Tip.Contains("-ITMENU"), "texto, icono (map-options) y ayuda: " + b.Text + " " + b.Glyph.ToString("X") + " " + b.Tip);
            }
            Check(CommandTable.Panels.SelectMany(p => p.Buttons).Count(b => b.Cmd == "ITMENU") == 1, "un solo botón de ITMENU");
        }

        /// <summary>
        /// AutoCAD no admite por COM dos entradas con la misma etiqueta en un mismo submenú («La opción de menú con la etiqueta … se
        /// encuentra en el menú desplegable»): en el árbol de la barra, ningún submenú repite etiqueta (como la escribe <c>MenuHost</c>).
        /// </summary>
        static void TestMenuLabelsUnique()
        {
            var root = BarMenu.Tree(CommandTable.Panels);
            var dups = new System.Collections.Generic.List<string>();
            foreach (var n in new[] { root }.Concat(root.All()).Where(x => x.Kind == MenuKind.Submenu))
                foreach (var g in n.Children.Where(c => c.Kind != MenuKind.Separator).GroupBy(c => c.Label.Replace("&", "y"), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                    dups.Add((n.Path.Length > 0 ? n.Path + " > " : "") + n.Text + ": «" + g.Key + "» ×" + g.Count());
            Check(dups.Count == 0, "etiquetas repetidas en un submenú: " + string.Join("; ", dups));
        }

        /// <summary>
        /// Nombres de submenú para AutoCAD por COM (spec 065): la primera vez, el texto tal cual; las siguientes, la tecla de acceso
        /// («&amp;») en otra letra, que se ve igual. Todas las variantes de un nombre son distintas y, sin «&amp;», dan el texto.
        /// </summary>
        static void TestSubmenuNames()
        {
            Check(BarMenu.SubmenuName("Utilidades", 0) == "Utilidades", "la primera vez, tal cual");
            Check(BarMenu.SubmenuName("Utilidades", 1) == "U&tilidades", "la segunda: " + BarMenu.SubmenuName("Utilidades", 1));
            var all = Enumerable.Range(0, 9).Select(k => BarMenu.SubmenuName("Utilidades", k)).ToList();
            Check(all.Distinct().Count() == all.Count, "todas distintas: " + string.Join(" ", all));
            Check(all.All(n => n.Replace("&", "") == "Utilidades"), "sin «&» se lee igual");
            Check(BarMenu.SubmenuName("Ver mapa", 3) == "Ver &mapa", "salta los espacios: " + BarMenu.SubmenuName("Ver mapa", 3));
            Check(BarMenu.SubmenuName("Ab", 5) == null, "sin letras suficientes: null");
        }

        /// <summary>Respuestas a las preguntas con palabras clave, en orden; "" es Intro (el valor por defecto) y null, cancelar.</summary>
        static Func<string, string[], string, string> Script(params string[] answers)
        {
            int i = 0;
            return (msg, keys, def) =>
            {
                if (i >= answers.Length) return null;
                string a = answers[i++];
                if (a == "") return def;
                if (a != null && !keys.Contains(a)) throw new Exception("«" + a + "» no es una opción de: " + msg);
                return a;
            };
        }

        static Func<string, string> Texts(params string[] answers)
        {
            int i = 0;
            return msg => i < answers.Length ? answers[i++] : null;
        }
    }
}
