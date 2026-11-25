using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;

namespace IMTerra.Core
{
    /// <summary>
    /// Generador del <c>.cui</c> parcial del menú de la barra de BricsCAD (spec 033). Texto puro, sin CAD: sale de
    /// <see cref="CommandTable"/>, la misma tabla que la cinta. Estructura medida en BricsCAD V25 (la que usa el programa de referencia):
    /// grupo de menú con una macro <c>^C^C_COMANDO </c> por comando y un menú raíz con un submenú por panel. No lleva
    /// espacios de trabajo: BricsCAD añade el menú a todos al cargar el parcial. Los nombres no pueden llevar «&amp;»
    /// (en el menú es la tecla de acceso y se pierde).
    /// </summary>
    public static class MenuCui
    {
        /// <summary>Nombre del grupo de menú: lo que se pregunta con <c>IsMenuGroupLoaded</c> y se descarga con <c>CUIUNLOAD</c>.</summary>
        public const string Group = "IMTERRA";

        const string RootUid = "IT_POP_ROOT";

        public static string Build(IReadOnlyList<CommandPanel> panels, string rootTitle = "IM-Terra")
        {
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

                // Una macro por comando (si un comando saliera en dos paneles, comparten la macro)
                w.WriteStartElement("MacroGroup");
                w.WriteAttributeString("Name", Group + "Macros");
                var done = new HashSet<string>();
                foreach (var panel in panels)
                    foreach (var b in panel.Buttons)
                    {
                        if (!done.Add(MacroUid(b))) continue;
                        w.WriteStartElement("MenuMacro");
                        w.WriteAttributeString("UID", MacroUid(b));
                        w.WriteStartElement("Macro");
                        w.WriteElementString("Name", b.Text);
                        w.WriteElementString("Command", "^C^C_" + b.Cmd + " ");
                        w.WriteElementString("HelpString", b.Tip + " (" + b.Cmd + ")");
                        w.WriteEndElement();
                        w.WriteEndElement();
                    }
                w.WriteEndElement();

                w.WriteStartElement("MenuRoot");
                w.WriteStartElement("PopMenuRoot");

                // Menú raíz
                w.WriteStartElement("PopMenu");
                w.WriteAttributeString("UID", RootUid);
                w.WriteElementString("Alias", Group);
                w.WriteElementString("Name", rootTitle);
                for (int i = 0; i < panels.Count; i++)
                {
                    w.WriteStartElement("PopMenuRef");
                    w.WriteAttributeString("pUID", PanelUid(i));
                    w.WriteEndElement();
                }
                w.WriteEndElement();

                // Un submenú por panel
                for (int i = 0; i < panels.Count; i++)
                {
                    w.WriteStartElement("PopMenu");
                    w.WriteAttributeString("UID", PanelUid(i));
                    w.WriteElementString("Name", panels[i].Title);
                    foreach (var b in panels[i].Buttons)
                    {
                        w.WriteStartElement("PopMenuItem");
                        w.WriteElementString("NameRef", b.Text);
                        w.WriteStartElement("MenuItem");
                        w.WriteStartElement("MacroRef");
                        w.WriteAttributeString("MenuMacroID", MacroUid(b));
                        w.WriteEndElement();
                        w.WriteEndElement();
                        w.WriteEndElement();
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

        static string MacroUid(CommandButton b) => "IT_M_" + b.Cmd;

        static string PanelUid(int index) => "IT_POP_" + (index + 1).ToString("00");
    }
}
