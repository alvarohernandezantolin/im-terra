using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace IMTerra.Core
{
    /// <summary>
    /// Generador del <c>.cui</c> parcial del menú de la barra de BricsCAD (specs 033 y 045). Texto puro, sin CAD: sale del árbol de <see cref="BarMenu"/> (el de
    /// REF25, con las órdenes de <see cref="CommandTable"/>). Estructura medida en BricsCAD V25 (la que usa el programa de referencia): grupo de menú con las macros y un menú raíz
    /// con submenús anidados y separadores. No lleva espacios de trabajo: BricsCAD añade el menú a todos al cargar el parcial. Los nombres no pueden llevar
    /// «&amp;» (en el menú es la tecla de acceso y se pierde).
    /// </summary>
    public static class MenuCui
    {
        /// <summary>Nombre del grupo de menú: lo que se pregunta con <c>IsMenuGroupLoaded</c> y se descarga con <c>CUIUNLOAD</c>.</summary>
        public const string Group = "IMTERRA";

        const string RootUid = "IT_POP_ROOT";

        public static string Build(IReadOnlyList<CommandPanel> panels, string rootTitle = BarMenu.RootTitle)
        {
            return Build(BarMenu.Tree(panels), panels, rootTitle);
        }

        /// <summary>El <c>.cui</c> de un árbol; <paramref name="panels"/> da el nombre y la ayuda de las órdenes de IM-Terra.</summary>
        public static string Build(MenuNode root, IReadOnlyList<CommandPanel> panels, string rootTitle = BarMenu.RootTitle)
        {
            var buttons = new Dictionary<string, CommandButton>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var b in panels.SelectMany(p => p.Buttons))
                if (!buttons.ContainsKey(b.Cmd)) buttons[b.Cmd] = b;

            var settings = new XmlWriterSettings
            {
                OmitXmlDeclaration = true,
                Indent = true,
                IndentChars = "  ",
                NewLineChars = "\n",
                NewLineHandling = NewLineHandling.Replace,
            };
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"no\" ?>\n");
            using (var w = XmlWriter.Create(new StringWriter(sb), settings))
            {
                w.WriteStartElement("CustSection");
                w.WriteAttributeString("xml", "lang", null, "en-US");
                w.WriteStartElement("MenuGroup");
                w.WriteAttributeString("Name", Group);

                // Una macro por orden de IM-Terra, una por orden del CAD y una por entrada pendiente o que no aplica
                w.WriteStartElement("MacroGroup");
                w.WriteAttributeString("Name", Group + "Macros");
                var done = new HashSet<string>();
                foreach (var n in root.All())
                {
                    if (n.Kind == MenuKind.Submenu || n.Kind == MenuKind.Separator) continue;
                    string uid = MacroUid(n);
                    if (!done.Add(uid)) continue;
                    string name, command, help;
                    if (n.Kind == MenuKind.Native)
                    {
                        name = n.Text; command = "^C^C_." + n.Cmd + " "; help = "Orden del CAD (" + n.Cmd + ")";
                    }
                    else if (n.Kind == MenuKind.Pending || n.Kind == MenuKind.NotApplicable)
                    {
                        name = n.Label; command = "^C^C_" + BarMenu.UnavailableCommand + " " + n.Id + " "; help = BarMenu.Explain(n);
                    }
                    else
                    {
                        CommandButton b;
                        bool known = buttons.TryGetValue(n.Cmd, out b);
                        name = known ? b.Text : n.Text; command = "^C^C_" + n.Cmd + " "; help = (known ? b.Tip : n.Text) + " (" + n.Cmd + ")";
                    }
                    w.WriteStartElement("MenuMacro");
                    w.WriteAttributeString("UID", uid);
                    w.WriteStartElement("Macro");
                    w.WriteElementString("Name", Clean(name));
                    w.WriteElementString("Command", command);
                    w.WriteElementString("HelpString", help);
                    w.WriteEndElement();
                    w.WriteEndElement();
                }
                w.WriteEndElement();

                w.WriteStartElement("MenuRoot");
                w.WriteStartElement("PopMenuRoot");

                // los submenús en preorden: primero el raíz, cada uno con las referencias a los suyos
                var menus = new List<MenuNode> { root };
                menus.AddRange(root.All().Where(n => n.Kind == MenuKind.Submenu));
                var uids = new Dictionary<MenuNode, string>();
                for (int i = 0; i < menus.Count; i++) uids[menus[i]] = i == 0 ? RootUid : "IT_POP_" + i.ToString("000");
                foreach (var menu in menus)
                {
                    w.WriteStartElement("PopMenu");
                    w.WriteAttributeString("UID", uids[menu]);
                    if (menu == root) w.WriteElementString("Alias", Group);
                    w.WriteElementString("Name", Clean(menu == root ? rootTitle : menu.Text));
                    foreach (var n in menu.Children)
                    {
                        if (n.Kind == MenuKind.Separator)
                        {
                            w.WriteStartElement("PopMenuItem");
                            w.WriteAttributeString("IsSeparator", "true");
                            w.WriteEndElement();
                        }
                        else if (n.Kind == MenuKind.Submenu)
                        {
                            w.WriteStartElement("PopMenuRef");
                            w.WriteAttributeString("pUID", uids[n]);
                            w.WriteEndElement();
                        }
                        else
                        {
                            w.WriteStartElement("PopMenuItem");
                            w.WriteElementString("NameRef", Clean(n.Label));
                            w.WriteStartElement("MenuItem");
                            w.WriteStartElement("MacroRef");
                            w.WriteAttributeString("MenuMacroID", MacroUid(n));
                            w.WriteEndElement();
                            w.WriteEndElement();
                            w.WriteEndElement();
                        }
                    }
                    w.WriteEndElement();
                }

                w.WriteEndElement(); // PopMenuRoot
                w.WriteEndElement(); // MenuRoot
                w.WriteEndElement(); // MenuGroup
                w.WriteEndElement(); // CustSection
            }
            return sb.ToString();
        }

        static string MacroUid(MenuNode n)
        {
            return n.Kind == MenuKind.Native ? "IT_N_" + n.Cmd : n.Kind == MenuKind.Pending || n.Kind == MenuKind.NotApplicable ? "IT_X_" + n.Id : "IT_M_" + n.Cmd;
        }

        static string Clean(string name) { return name.Replace("&", "y"); }
    }
}
