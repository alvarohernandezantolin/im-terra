using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// El árbol del menú «IM-Terra» de la barra (spec 045): el original con la orden de cada entrada y, al final, «Propios de IM-Terra» con las órdenes de la
    /// tabla que no corresponden a ninguna entrada original (así ninguna desaparece del menú).
    /// </summary>
    public static class BarMenu
    {
        public const string RootTitle = "IM-Terra";
        public const string OwnTitle = "Propios de IM-Terra";
        /// <summary>Orden que explica una entrada pendiente o que no aplica.</summary>
        public const string UnavailableCommand = "ITNODISPONIBLE";
        /// <summary>Orden del resumen de lo que falta; está en «Propios de IM-Terra» pero no en la cinta.</summary>
        public const string PendingCommand = "ITMENUPENDIENTE";
        static readonly string AboutRef = RefProgram.Expand("Acerca de {TM}...");
        const string AboutOwn = "Acerca de IM-Terra...";

        /// <summary>Interpreta el texto sangrado de <see cref="BarMenuData"/>.</summary>
        public static MenuNode Parse(string text)
        {
            if (text == null) throw new ArgumentNullException("text");
            var root = new MenuNode { Kind = MenuKind.Submenu, Text = RootTitle };
            var stack = new List<MenuNode> { root };
            int lineNo = 0, next = 0;
            foreach (string raw in text.Split('\n'))
            {
                lineNo++;
                string line = raw.TrimEnd('\r', ' ');
                if (line.Length == 0) continue;
                int spaces = line.Length - line.TrimStart(' ').Length;
                int level = spaces / 2;
                if (spaces % 2 != 0 || level > stack.Count - 1) throw new FormatException("Menú, línea " + lineNo + ": sangrado incorrecto.");
                stack.RemoveRange(level + 1, stack.Count - level - 1);
                var parent = stack[level];
                string s = line.Substring(spaces);
                var node = new MenuNode { Path = string.Join(" > ", stack.Skip(1).Select(n => n.Text)) };
                if (s == "~") node.Kind = MenuKind.Separator;
                else if (s[0] == '>') { node.Kind = MenuKind.Submenu; node.Text = s.Substring(1); }
                else
                {
                    int bar = s.IndexOf('|');
                    node.Text = bar < 0 ? s : s.Substring(0, bar);
                    string a = bar < 0 ? "" : s.Substring(bar + 1);
                    if (a.Length == 0) node.Kind = MenuKind.Pending;
                    else if (a[0] == '!') { node.Kind = MenuKind.NotApplicable; node.Reason = a.Substring(1); }
                    else if (a[0] == '_') { node.Kind = MenuKind.Native; node.Cmd = a.Substring(1); }
                    else if (a[0] == '~') { node.Kind = MenuKind.Partial; node.Cmd = a.Substring(1); }
                    else { node.Kind = MenuKind.Command; node.Cmd = a; }
                    if (node.Kind == MenuKind.Pending || node.Kind == MenuKind.NotApplicable) node.Id = "P" + (++next).ToString("000");
                }
                parent.Children.Add(node);
                if (node.Kind == MenuKind.Submenu) stack.Add(node);
            }
            return root;
        }

        /// <summary>El árbol original tal cual (con su texto de «Acerca de»), para compararlo con su <c>.cui</c>.</summary>
        public static MenuNode RefTree() { return Parse(RefProgram.Expand(BarMenuData.Text)); }

        /// <summary>El menú que se carga: el original con «Acerca de IM-Terra» y el submenú de órdenes propias.</summary>
        public static MenuNode Tree(IReadOnlyList<CommandPanel> panels)
        {
            if (panels == null) throw new ArgumentNullException("panels");
            var root = RefTree();
            foreach (var n in root.All()) if (n.Text == AboutRef) n.Text = AboutOwn;
            var used = new HashSet<string>(root.All().Where(n => n.Kind == MenuKind.Command || n.Kind == MenuKind.Partial).Select(n => n.Cmd), StringComparer.OrdinalIgnoreCase);
            var own = new MenuNode { Kind = MenuKind.Submenu, Text = OwnTitle };
            foreach (var panel in panels)
            {
                var rest = panel.Buttons.Where(b => !used.Contains(b.Cmd)).ToList();
                if (rest.Count == 0) continue;
                var sub = new MenuNode { Kind = MenuKind.Submenu, Text = panel.Title, Path = OwnTitle };
                foreach (var b in rest)
                {
                    sub.Children.Add(new MenuNode { Kind = MenuKind.Command, Text = b.Text, Cmd = b.Cmd, Path = OwnTitle + " > " + panel.Title });
                    used.Add(b.Cmd);
                }
                own.Children.Add(sub);
            }
            own.Children.Add(new MenuNode { Kind = MenuKind.Separator, Path = OwnTitle });
            own.Children.Add(new MenuNode { Kind = MenuKind.Command, Text = "Funciones pendientes del menú", Cmd = PendingCommand, Path = OwnTitle });
            if (own.Children.Count > 0)
            {
                root.Children.Add(new MenuNode { Kind = MenuKind.Separator });
                root.Children.Add(own);
            }
            return root;
        }

        /// <summary>
        /// Nombre con el que se crea por COM la vez <paramref name="k"/> (0, 1, 2…) que aparece un submenú con ese texto en el menú
        /// (spec 065). AutoCAD no admite dos submenús con el mismo nombre en un menú («La opción de menú con la etiqueta … se encuentra
        /// en el menú desplegable»), aunque estén en sitios distintos: la primera vez va tal cual y las siguientes con la tecla de acceso
        /// («&amp;») delante de otra letra, que se ve igual (solo cambia la letra subrayada con Alt). Null si no quedan letras.
        /// </summary>
        public static string SubmenuName(string text, int k)
        {
            if (k == 0) return text;
            int seen = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (!char.IsLetter(text[i])) continue;
                if (++seen == k + 1) return text.Insert(i, "&");
            }
            return null;
        }

        /// <summary>Títulos de los submenús de primer nivel, en su orden (para ordenar la barra, RF-15).</summary>
        public static List<string> TopTitles(MenuNode root)
            => root == null ? new List<string>() : root.Children.Where(c => c.Kind == MenuKind.Submenu).Select(c => c.Text).Distinct().ToList();

        /// <summary>
        /// El menú con los submenús de primer nivel en el orden del usuario (spec 065, RF-15, RF-17, D-8 a), sin tocar
        /// <paramref name="root"/>. Los submenús intercambian sus puestos, cada uno con las entradas sueltas que lleva pegadas detrás
        /// (como «Perfil Rápido» tras «Curvado/Cartografía»); los separadores y las entradas sueltas que van tras un separador
        /// («Visión», «Acerca de») se quedan donde están. Lo que no nombra el orden va detrás de su anterior por defecto
        /// (<see cref="MenuLayout.Merge"/>); lo desconocido se ignora. Dentro de cada submenú no cambia nada (son los mismos nodos).
        /// </summary>
        public static MenuNode Arrange(MenuNode root, IList<string> order)
        {
            if (root == null) throw new ArgumentNullException("root");
            if (order == null || order.Count == 0) return root;
            // Puestos: cada submenú con sus entradas sueltas pegadas; el resto, fijo
            var slots = new List<int>();
            var blocks = new Dictionary<string, List<MenuNode>>(StringComparer.OrdinalIgnoreCase);
            var titles = new List<string>();
            List<MenuNode> current = null;
            for (int i = 0; i < root.Children.Count; i++)
            {
                var c = root.Children[i];
                if (c.Kind == MenuKind.Submenu && !blocks.ContainsKey(c.Text))
                {
                    current = new List<MenuNode> { c };
                    blocks[c.Text] = current;
                    titles.Add(c.Text);
                    slots.Add(i);
                }
                else if (c.Kind == MenuKind.Separator || c.Kind == MenuKind.Submenu) current = null;
                else if (current != null) current.Add(c);
            }
            var wanted = MenuLayout.Merge(order, titles);
            var res = new MenuNode { Kind = root.Kind, Text = root.Text, Cmd = root.Cmd, Reason = root.Reason, Id = root.Id, Path = root.Path };
            int next = 0;
            var moved = new HashSet<MenuNode>(blocks.Values.SelectMany(b => b));
            for (int i = 0; i < root.Children.Count; i++)
            {
                if (slots.Contains(i)) res.Children.AddRange(blocks[wanted[next++]]);
                else if (!moved.Contains(root.Children[i])) res.Children.Add(root.Children[i]);
            }
            return res;
        }

        /// <summary>La entrada pendiente o que no aplica con ese identificador, o null.</summary>
        public static MenuNode Find(MenuNode root, string id)
        {
            return root.All().FirstOrDefault(n => n.Id.Length > 0 && string.Equals(n.Id, (id ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Texto que explica una entrada pendiente o que no aplica.</summary>
        public static string Explain(MenuNode n)
        {
            if (n == null) return "Esa entrada no está en el menú de esta versión de IM-Terra.";
            string where = n.Path.Length > 0 ? " (en el menú de la barra: " + n.Path + ")" : " (en el menú de la barra)";
            return n.Kind == MenuKind.NotApplicable
                ? "«" + n.Text + "»" + where + " no aplica a IM-Terra. " + n.Reason
                : "«" + n.Text + "»" + where + " todavía no está en IM-Terra.";
        }

        /// <summary>Recuento de un submenú de primer nivel.</summary>
        public sealed class Coverage
        {
            public string Menu = "";
            public int Done, Partial, Native, NotApplicable, Pending;
            public int Total { get { return Done + Partial + Native + NotApplicable + Pending; } }
        }

        /// <summary>Mapa de cobertura por submenú de primer nivel del menú original (las entradas sueltas van en «(menú principal)»).</summary>
        public static List<Coverage> Map(MenuNode refData)
        {
            var res = new List<Coverage>();
            var loose = new Coverage { Menu = "(menú principal)" };
            foreach (var top in refData.Children)
            {
                if (top.Kind == MenuKind.Separator || top.Text == OwnTitle) continue;
                var c = top.Kind == MenuKind.Submenu ? new Coverage { Menu = top.Text } : loose;
                foreach (var n in top.Kind == MenuKind.Submenu ? top.All() : new[] { top })
                {
                    switch (n.Kind)
                    {
                        case MenuKind.Command: c.Done++; break;
                        case MenuKind.Partial: c.Partial++; break;
                        case MenuKind.Native: c.Native++; break;
                        case MenuKind.NotApplicable: c.NotApplicable++; break;
                        case MenuKind.Pending: c.Pending++; break;
                    }
                }
                if (c != loose) res.Add(c);
            }
            if (loose.Total > 0) res.Add(loose);
            return res;
        }

        /// <summary>El mapa como texto, con las entradas pendientes de cada submenú.</summary>
        public static string Report(MenuNode refData, bool listPending)
        {
            var map = Map(refData);
            var sb = new StringBuilder();
            sb.Append("Menú de la barra en IM-Terra: submenú — hechas / en parte / del CAD / no aplican / pendientes (total)\n");
            foreach (var c in map)
                sb.Append("  ").Append(c.Menu).Append(": ").Append(c.Done).Append(" / ").Append(c.Partial).Append(" / ").Append(c.Native).Append(" / ").Append(c.NotApplicable).Append(" / ").Append(c.Pending)
                  .Append(" (").Append(c.Total).Append(")\n");
            sb.Append("  TOTAL: ").Append(map.Sum(c => c.Done)).Append(" / ").Append(map.Sum(c => c.Partial)).Append(" / ").Append(map.Sum(c => c.Native)).Append(" / ").Append(map.Sum(c => c.NotApplicable))
              .Append(" / ").Append(map.Sum(c => c.Pending)).Append(" (").Append(map.Sum(c => c.Total)).Append(")\n");
            if (listPending)
                foreach (var g in refData.All().Where(n => n.Kind == MenuKind.Pending).GroupBy(n => n.Path))
                    sb.Append("\n").Append(g.Key.Length == 0 ? "(menú principal)" : g.Key).Append(": ").Append(string.Join("; ", g.Select(n => n.Text.TrimEnd('.', ' ')))).Append(".\n");
            return sb.ToString();
        }
    }
}
