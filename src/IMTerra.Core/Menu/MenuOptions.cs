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
    }

    /// <summary>Lo que se construye en la cinta según <see cref="MenuOptions"/> (spec 065, RF-1, RF-4, RF-8).</summary>
    public static class MenuLayout
    {
        /// <summary>
        /// Pestañas que se ven, en su orden, cada una solo con sus paneles visibles (los mismos objetos de la tabla). Una pestaña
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
            foreach (var t in tabs)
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
