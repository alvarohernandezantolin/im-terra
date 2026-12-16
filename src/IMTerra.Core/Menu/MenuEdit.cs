using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Cambios de <c>ITMENU</c> y <c>-ITMENU</c> sobre <see cref="MenuOptions"/> (spec 065, RF-4, RF-7, RF-8). Cada cambio devuelve
    /// null si se aplicó, o el mensaje para el usuario si no; en ese caso las opciones quedan como estaban. Nunca deja IM-Terra
    /// sin cinta y sin barra de menús a la vez (RF-8).
    /// </summary>
    public static class MenuEdit
    {
        const string TitlePrefix = "IM-Terra ";

        /// <summary>RF-8: por qué no se acepta ocultarlo todo.</summary>
        public const string NothingVisible =
            "IM-Terra no puede quedar oculto en la cinta y en la barra de menús a la vez: deje a la vista al menos una de las dos. "
          + "Las órdenes IT… y ITAYUDA siguen disponibles en la línea de órdenes.";

        /// <summary>
        /// Pestaña por su <c>Id</c> (<c>ITCP_TAB_VOL</c>), por el final del <c>Id</c> (<c>VOL</c>), por su título
        /// (<c>IM-Terra Perfiles y volúmenes</c>) o por el título sin «IM-Terra »; sin distinguir mayúsculas. Null si no existe.
        /// </summary>
        public static CommandTab FindTab(IReadOnlyList<CommandTab> tabs, string name)
        {
            if (tabs == null || string.IsNullOrWhiteSpace(name)) return null;
            name = name.Trim();
            foreach (var t in tabs)
            {
                if (Same(t.Id, name) || Same(t.Title, name)) return t;
                if (t.Id.StartsWith("ITCP_TAB_", StringComparison.Ordinal) && Same(t.Id.Substring("ITCP_TAB_".Length), name)) return t;
                if (t.Title.StartsWith(TitlePrefix, StringComparison.Ordinal) && Same(t.Title.Substring(TitlePrefix.Length), name)) return t;
            }
            return null;
        }

        /// <summary>Panel por su título, sin distinguir mayúsculas. Null si no existe.</summary>
        public static CommandPanel FindPanel(IReadOnlyList<CommandTab> tabs, string name)
        {
            if (tabs == null || string.IsNullOrWhiteSpace(name)) return null;
            name = name.Trim();
            return tabs.SelectMany(t => t.Panels).FirstOrDefault(p => Same(p.Title, name));
        }

        public static string SetRibbon(MenuOptions o, bool show, IReadOnlyList<CommandTab> tabs)
            => Change(o, tabs, c => c.ShowRibbon = show);

        public static string SetMenuBar(MenuOptions o, bool show, IReadOnlyList<CommandTab> tabs)
            => Change(o, tabs, c => c.ShowMenuBar = show);

        public static string SetTab(MenuOptions o, string name, bool show, IReadOnlyList<CommandTab> tabs)
        {
            var t = FindTab(tabs, name);
            if (t == null)
                return "No hay ninguna pestaña «" + name + "». Pestañas: "
                     + string.Join(", ", (tabs ?? new List<CommandTab>()).Select(x => x.Id + " (" + x.Title + ")")) + ".";
            return Change(o, tabs, c => Toggle(c.HiddenTabs, t.Id, show));
        }

        public static string SetPanel(MenuOptions o, string name, bool show, IReadOnlyList<CommandTab> tabs)
        {
            var p = FindPanel(tabs, name);
            if (p == null)
                return "No hay ningún panel «" + name + "». Paneles: "
                     + string.Join(", ", (tabs ?? new List<CommandTab>()).SelectMany(x => x.Panels).Select(x => x.Title)) + ".";
            return Change(o, tabs, c => Toggle(c.HiddenPanels, p.Title, show));
        }

        /// <summary>Vuelve a los valores por defecto: cinta y barra a la vista, sin nada oculto (D-2).</summary>
        public static void Reset(MenuOptions o)
        {
            if (o == null) return;
            CopyInto(new MenuOptions(), o);
        }

        /// <summary>Resumen de lo elegido, para la línea de órdenes y las sondas.</summary>
        public static string Describe(MenuOptions o, IReadOnlyList<CommandTab> tabs)
        {
            if (o == null) o = new MenuOptions();
            var sb = new StringBuilder();
            sb.AppendLine("Cinta: " + (o.ShowRibbon ? "sí" : "no") + ". Barra de menús: " + (o.ShowMenuBar ? "sí" : "no") + ".");
            var visible = MenuLayout.VisibleTabs(o, tabs);
            foreach (var t in tabs ?? new List<CommandTab>())
            {
                var v = visible.FirstOrDefault(x => x.Id == t.Id);
                var hidden = t.Panels.Where(p => v == null || !v.Panels.Contains(p)).Select(p => p.Title).ToList();
                string state = v == null ? "oculta" : hidden.Count == 0 ? "a la vista" : "a la vista, sin " + string.Join(", ", hidden);
                sb.AppendLine("  " + t.Title + " (" + t.Id + "): " + state);
            }
            return sb.ToString();
        }

        // Casillas del cuadro de ITMENU (T5.2). No rechazan nada: RF-8 se comprueba al aceptar (MenuLayout.CanAccept).

        /// <summary>Casilla de la pestaña: marcada si no está oculta.</summary>
        public static bool TabChecked(MenuOptions o, CommandTab tab)
            => !(o.HiddenTabs ?? new List<string>()).Any(x => Same(x, tab.Id));

        /// <summary>Casilla del panel: marcada si su pestaña y él están a la vista.</summary>
        public static bool PanelChecked(MenuOptions o, CommandTab tab, CommandPanel panel)
            => TabChecked(o, tab) && !(o.HiddenPanels ?? new List<string>()).Any(x => Same(x, panel.Title));

        /// <summary>
        /// Marca o desmarca la pestaña. Desmarcada, sus paneles se ven desmarcados pero se recuerda cuáles estaban ocultos; al
        /// marcarla vuelven como estaban, o todos si estaban todos ocultos (para que la pestaña se vea).
        /// </summary>
        public static void CheckTab(MenuOptions o, CommandTab tab, bool check)
        {
            Toggle(o.HiddenTabs, tab.Id, check);
            if (check && tab.Panels.All(p => o.HiddenPanels.Any(x => Same(x, p.Title))))
                foreach (var p in tab.Panels) Toggle(o.HiddenPanels, p.Title, true);
        }

        /// <summary>Marca o desmarca el panel; marcar un panel de una pestaña oculta la muestra, solo con los paneles que no estaban ocultos.</summary>
        public static void CheckPanel(MenuOptions o, CommandTab tab, CommandPanel panel, bool check)
        {
            Toggle(o.HiddenPanels, panel.Title, check);
            if (check) Toggle(o.HiddenTabs, tab.Id, true);
        }

        /// <summary>Palabras clave de <c>-ITMENU</c> (sin tildes ni eñes, como el resto de órdenes).</summary>
        public static readonly string[] Options = { "Cinta", "Barra", "Pestana", "Panel", "Restablecer", "Salir" };

        /// <summary>
        /// Diálogo de <c>-ITMENU</c> por línea de órdenes (T5.1), sin CAD: <paramref name="keyword"/> pregunta con palabras clave
        /// (mensaje, claves, por defecto; null si se cancela), <paramref name="text"/> pide un nombre (null si se cancela) y
        /// <paramref name="say"/> escribe. Cambia <paramref name="o"/> y devuelve true si hubo algún cambio, para que la orden
        /// guarde y aplique (RF-6, RF-7). Un nombre «?» lista las pestañas o los paneles.
        /// </summary>
        public static bool CommandLine(MenuOptions o, IReadOnlyList<CommandTab> tabs,
            Func<string, string[], string, string> keyword, Func<string, string> text, Action<string> say)
        {
            bool changed = false;
            say(Describe(o, tabs));
            while (true)
            {
                string k = keyword("Opción [Cinta/Barra/Pestana/Panel/Restablecer/Salir] <Salir>: ", Options, "Salir");
                if (k == null || k == "Salir") return changed;
                string error = null;
                switch (k)
                {
                    case "Cinta":
                    case "Barra":
                    {
                        bool ribbon = k == "Cinta";
                        bool now = ribbon ? o.ShowRibbon : o.ShowMenuBar;
                        bool? show = YesNo(keyword, (ribbon ? "¿Mostrar la cinta de IM-Terra?" : "¿Mostrar el menú «IM-Terra» en la barra de menús?"), now);
                        if (show == null) continue;
                        error = ribbon ? SetRibbon(o, show.Value, tabs) : SetMenuBar(o, show.Value, tabs);
                        break;
                    }
                    case "Pestana":
                    case "Panel":
                    {
                        bool tab = k == "Pestana";
                        string name = text(tab ? "Pestaña (Id o título; ? para la lista)" : "Panel (título; ? para la lista)");
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (name.Trim() == "?")
                        {
                            say(tab ? string.Join("\n", tabs.Select(t => "  " + t.Id + " (" + t.Title + ")"))
                                    : string.Join("\n", tabs.Select(t => "  " + t.Title + ": " + string.Join(", ", t.Panels.Select(p => p.Title)))));
                            continue;
                        }
                        bool exists = tab ? FindTab(tabs, name) != null : FindPanel(tabs, name) != null;
                        if (!exists) { error = tab ? SetTab(o, name, true, tabs) : SetPanel(o, name, true, tabs); break; }
                        bool hiddenNow = tab ? o.HiddenTabs.Any(x => Same(x, FindTab(tabs, name).Id))
                                             : o.HiddenPanels.Any(x => Same(x, FindPanel(tabs, name).Title));
                        bool? show = YesNo(keyword, "¿Mostrar " + (tab ? "la pestaña «" + FindTab(tabs, name).Title : "el panel «" + FindPanel(tabs, name).Title) + "»?", !hiddenNow);
                        if (show == null) continue;
                        error = tab ? SetTab(o, name, show.Value, tabs) : SetPanel(o, name, show.Value, tabs);
                        break;
                    }
                    case "Restablecer":
                        Reset(o);
                        break;
                }
                if (error != null) say(error);
                else { changed = true; say(Describe(o, tabs)); }
            }
        }

        static bool? YesNo(Func<string, string[], string, string> keyword, string question, bool def)
        {
            string d = def ? "Si" : "No";
            string k = keyword(question + " [Si/No] <" + d + ">: ", new[] { "Si", "No" }, d);
            if (k == null) return null;
            return k == "Si";
        }

        /// <summary>Aplica el cambio a una copia; si con ella IM-Terra no se vería, no toca las opciones y devuelve el mensaje de RF-8.</summary>
        static string Change(MenuOptions o, IReadOnlyList<CommandTab> tabs, Action<MenuOptions> change)
        {
            if (o == null) throw new ArgumentNullException(nameof(o));
            var copy = Copy(o);
            change(copy);
            if (!MenuLayout.CanAccept(copy, tabs)) return NothingVisible;
            CopyInto(copy, o);
            return null;
        }

        static void Toggle(List<string> hidden, string name, bool show)
        {
            hidden.RemoveAll(x => Same(x, name));
            if (!show) hidden.Add(name);
        }

        static MenuOptions Copy(MenuOptions o) => new MenuOptions
        {
            ShowRibbon = o.ShowRibbon,
            ShowMenuBar = o.ShowMenuBar,
            HiddenTabs = new List<string>(o.HiddenTabs ?? new List<string>()),
            HiddenPanels = new List<string>(o.HiddenPanels ?? new List<string>()),
        };

        static void CopyInto(MenuOptions from, MenuOptions to)
        {
            to.ShowRibbon = from.ShowRibbon;
            to.ShowMenuBar = from.ShowMenuBar;
            to.HiddenTabs = new List<string>(from.HiddenTabs);
            to.HiddenPanels = new List<string>(from.HiddenPanels);
        }

        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
