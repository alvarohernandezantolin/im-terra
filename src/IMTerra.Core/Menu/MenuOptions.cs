using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Qué muestra IM-Terra: cinta, menú de la barra, y qué pestañas y paneles de la cinta (spec 065, RF-4, RF-7). Se guarda en
    /// <c>config.xml</c> dentro de <c>AppSettings</c>; está en el núcleo para poder probarla sin CAD. Un <c>config.xml</c> sin esta
    /// sección, o con ella a medias, da los valores por defecto: la cinta y la barra a la vista, sin nada oculto (D-2).
    /// </summary>
    public sealed class MenuOptions
    {
        public bool ShowRibbon { get; set; } = true;
        public bool ShowMenuBar { get; set; } = true;
        /// <summary><c>Id</c> de las pestañas ocultas (<see cref="CommandTab.Id"/>).</summary>
        public List<string> HiddenTabs { get; set; } = new List<string>();
        /// <summary>Títulos de los paneles ocultos (<see cref="CommandPanel.Title"/>).</summary>
        public List<string> HiddenPanels { get; set; } = new List<string>();
        /// <summary>
        /// Orden propio de la cinta (RF-13, RF-14): las pestañas en el orden elegido, cada una con los títulos de sus paneles en su
        /// orden. Vacío: el reparto de RF-1. Se mezcla con la tabla con <see cref="MenuLayout.Arrange"/>.
        /// </summary>
        public List<TabLayout> Order { get; set; } = new List<TabLayout>();
        /// <summary>Orden propio de los submenús de primer nivel del menú «IM-Terra» de la barra (RF-15). Vacío: el de la spec 045.</summary>
        public List<string> BarOrder { get; set; } = new List<string>();
    }

    /// <summary>Una pestaña en el orden propio del usuario: su <c>Id</c> y los títulos de sus paneles, en orden (spec 065, RF-14).</summary>
    public sealed class TabLayout
    {
        [System.Xml.Serialization.XmlAttribute] public string Id { get; set; } = "";
        public List<string> Panels { get; set; } = new List<string>();
    }

    /// <summary>Lo que se construye en la cinta según <see cref="MenuOptions"/> (spec 065, RF-1, RF-4, RF-8).</summary>
    public static class MenuLayout
    {
        /// <summary>
        /// Todas las pestañas con todos sus paneles en el orden del usuario (RF-13, RF-14, RF-17), con los mismos paneles de la
        /// tabla. Cada panel va a la pestaña y posición que diga <see cref="MenuOptions.Order"/> la primera vez que aparece; lo que no
        /// está (una pestaña o un panel nuevos) va a su sitio por defecto (<see cref="Merge"/>); lo que ya no existe y las
        /// repeticiones se ignoran. Una pestaña vaciada sigue en la lista, sin paneles. No distingue mayúsculas.
        /// </summary>
        public static IReadOnlyList<CommandTab> Arrange(MenuOptions options, IReadOnlyList<CommandTab> tabs)
        {
            var res = new List<CommandTab>();
            if (tabs == null) return res;
            var order = (options != null ? options.Order : null) ?? new List<TabLayout>();
            var cmp = StringComparer.OrdinalIgnoreCase;
            var tabById = new Dictionary<string, CommandTab>(cmp);
            var panelByTitle = new Dictionary<string, CommandPanel>(cmp);
            foreach (var t in tabs)
            {
                if (!tabById.ContainsKey(t.Id)) tabById[t.Id] = t;
                foreach (var p in t.Panels) if (!panelByTitle.ContainsKey(p.Title)) panelByTitle[p.Title] = p;
            }

            // Lo que dice el usuario: pestañas conocidas (la primera vez) y, en cada una, sus paneles conocidos no colocados antes
            var userTabs = new List<string>();
            var userPanels = new Dictionary<string, List<string>>(cmp);
            var placed = new HashSet<string>(cmp);
            foreach (var l in order)
            {
                if (l == null || l.Id == null || !tabById.ContainsKey(l.Id)) continue;
                string id = tabById[l.Id].Id;
                if (!userPanels.ContainsKey(id)) { userTabs.Add(id); userPanels[id] = new List<string>(); }
                foreach (var title in l.Panels ?? new List<string>())
                {
                    if (title == null || !panelByTitle.ContainsKey(title) || !placed.Add(title)) continue;
                    userPanels[id].Add(panelByTitle[title].Title);
                }
            }

            foreach (var id in Merge(userTabs, tabs.Select(t => t.Id).ToList()))
            {
                var t = tabById[id];
                List<string> mine;
                if (!userPanels.TryGetValue(id, out mine)) mine = new List<string>();
                // Los paneles de la tabla de esta pestaña que el usuario no ha puesto en ninguna van a su sitio por defecto
                var defaults = t.Panels.Select(p => p.Title).Where(x => !placed.Contains(x) || mine.Contains(x, cmp)).ToList();
                var titles = Merge(mine, defaults, true);
                res.Add(new CommandTab { Id = t.Id, Title = t.Title, Panels = titles.Select(x => panelByTitle[x]).ToList() });
            }
            return res;
        }

        /// <summary>
        /// Mezcla un orden del usuario con el orden por defecto (RF-17): lo del usuario que exista, en su orden y sin repetir; lo
        /// que falta, detrás del anterior por defecto que ya esté (o al principio si no hay ninguno). Lo desconocido se ignora, salvo
        /// con <paramref name="keepUser"/>: lo del usuario ya está comprobado (un panel llevado desde otra pestaña) y se deja.
        /// </summary>
        public static List<string> Merge(IEnumerable<string> user, IList<string> defaults, bool keepUser = false)
        {
            var cmp = StringComparer.OrdinalIgnoreCase;
            var known = new HashSet<string>(defaults, cmp);
            var res = new List<string>();
            var seen = new HashSet<string>(cmp);
            foreach (var x in user ?? Enumerable.Empty<string>())
                if (x != null && (keepUser || known.Contains(x)) && seen.Add(x)) res.Add(known.Contains(x) ? defaults.First(d => cmp.Equals(d, x)) : x);
            for (int i = 0; i < defaults.Count; i++)
            {
                if (!seen.Add(defaults[i])) continue;
                int at = 0;
                for (int j = i - 1; j >= 0; j--)
                {
                    int k = res.FindIndex(r => cmp.Equals(r, defaults[j]));
                    if (k >= 0) { at = k + 1; break; }
                }
                res.Insert(at, defaults[i]);
            }
            return res;
        }

        /// <summary>
        /// Pestañas que se ven, en el orden del usuario (<see cref="Arrange"/>), cada una solo con sus paneles visibles (los mismos objetos de la tabla). Una pestaña
        /// oculta, o sin ningún panel visible, no aparece; con la cinta oculta no hay ninguna. Los nombres desconocidos se ignoran
        /// y no se distinguen mayúsculas.
        /// </summary>
        public static IReadOnlyList<CommandTab> VisibleTabs(MenuOptions options, IReadOnlyList<CommandTab> tabs)
        {
            var res = new List<CommandTab>();
            if (options == null) options = new MenuOptions();
            if (!options.ShowRibbon || tabs == null) return res;
            var hiddenTabs = new HashSet<string>(options.HiddenTabs ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var hiddenPanels = new HashSet<string>(options.HiddenPanels ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            foreach (var t in Arrange(options, tabs))
            {
                if (hiddenTabs.Contains(t.Id)) continue;
                var panels = t.Panels.Where(p => !hiddenPanels.Contains(p.Title)).ToList();
                if (panels.Count == 0) continue;
                res.Add(new CommandTab { Id = t.Id, Title = t.Title, Panels = panels });
            }
            return res;
        }

        /// <summary>
        /// RF-5: aviso si se ha elegido el menú de la barra (o no hay configuración: por defecto se elige, D-2) y el CAD la tiene
        /// oculta (<c>MENUBAR</c> = 0); null si no hay nada que avisar. Solo explica cómo mostrarla: nunca cambia <c>MENUBAR</c>.
        /// </summary>
        public static string MenuBarWarning(MenuOptions options, int menubar)
        {
            if (options == null) options = new MenuOptions();
            if (!options.ShowMenuBar || menubar != 0) return null;
            return "IM-Terra: el menú «IM-Terra» está en la barra de menús, pero la barra está oculta (MENUBAR = 0). "
                 + "Para verla, escriba MENUBAR y responda 1.";
        }

        /// <summary>RF-8: falso si con estas opciones IM-Terra no se vería ni en la cinta ni en la barra de menús.</summary>
        public static bool CanAccept(MenuOptions options, IReadOnlyList<CommandTab> tabs)
        {
            if (options == null) return true;
            return options.ShowMenuBar || VisibleTabs(options, tabs).Count > 0;
        }
    }
}
