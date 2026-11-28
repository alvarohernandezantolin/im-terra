using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Spec 033, RF-2: la tabla única de la cinta y el menú (mismo orden y recuento que la cinta de la 015).</summary>
        static void TestCommandTable()
        {
            var p = CommandTable.Panels;
            string[] titles = { "Puntos", "Edición de puntos", "Superficies", "Curvado", "Perfiles", "Volúmenes", "Diagrama de masas", "Superficies del trabajo", "Movimientos de tierras", "Mapas", "Mallas", "Curvas", "Transformaciones", "Bases", "Replanteo", "Ejes", "Alineaciones", "Rasantes", "Secciones", "Peraltes", "Segmentos", "Transversales", "Hojas", "Utilidades", "Viales", "Infraestructuras", "Imágenes", "Presentación", "Ayuda" };
            int[] counts = { 8, 13, 9, 4, 4, 1, 1, 2, 3, 8, 11, 11, 6, 10, 4, 7, 5, 7, 4, 5, 29, 28, 6, 5, 3, 2, 6, 3, 2 };
            int[] large = { 3, 4, 3, 4, 2, 1, 1, 2, 3, 3, 3, 3, 3, 3, 2, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 2, 2, 2, 1 };
            Check(p.Count == titles.Length, "paneles: " + p.Count + " (esperados " + titles.Length + ")");
            for (int i = 0; i < Math.Min(p.Count, titles.Length); i++)
            {
                Check(p[i].Title == titles[i], "panel " + i + ": «" + p[i].Title + "» (esperado «" + titles[i] + "»)");
                Check(p[i].Buttons.Count == counts[i], "botones de " + titles[i] + ": " + p[i].Buttons.Count + " (esperados " + counts[i] + ")");
                Check(p[i].Large == large[i], "botones grandes de " + titles[i] + ": " + p[i].Large + " (esperados " + large[i] + ")");
                Check(p[i].Large >= 1 && p[i].Large <= p[i].Buttons.Count, "grandes dentro del rango en " + titles[i]);
            }
            var all = p.SelectMany(x => x.Buttons).ToList();
            Check(all.Count == 207, "total de botones: " + all.Count + " (esperados 207)");
            Check(all.Select(b => b.Cmd).Distinct(StringComparer.OrdinalIgnoreCase).Count() == all.Count, "comandos repetidos en la tabla");
            foreach (var b in all)
            {
                Check(b.Cmd != null && Regex.IsMatch(b.Cmd, "^IT[A-Z]+$"), "comando no válido: " + b.Cmd);
                Check(!string.IsNullOrWhiteSpace(b.Text), "texto vacío en " + b.Cmd);
                Check(!string.IsNullOrWhiteSpace(b.Tip), "ayuda vacía en " + b.Cmd);
                Check(b.Glyph > 0, "glifo sin definir en " + b.Cmd);
                Check(b.Text != null && b.Text.IndexOf('&') < 0, "el texto no puede llevar «&» (es tecla de acceso en el menú): " + b.Text);
            }
        }

        /// <summary>Spec 033, RF-1 y RF-3: el <c>.cui</c> parcial generado desde la tabla.</summary>
        static void TestMenuCui()
        {
            var panels = CommandTable.Panels;
            string xml = MenuCui.Build(panels);
            Check(xml.Length > 0, "el .cui está vacío");
            Check(xml == MenuCui.Build(panels), "dos generaciones seguidas dan textos distintos");
            Check(xml.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\""), "falta la declaración XML UTF-8");
            Check(xml.IndexOf("Workspace", StringComparison.OrdinalIgnoreCase) < 0, "el parcial no debe llevar espacios de trabajo (BricsCAD los añade solo, T0.2)");
            XDocument doc = XDocument.Parse(xml);
            var root = doc.Root;
            Check(root.Name.LocalName == "CustSection", "raíz: " + root.Name.LocalName);
            var grp = root.Element("MenuGroup");
            Check(grp != null && (string)grp.Attribute("Name") == "IMTERRA", "grupo de menú IMTERRA");

            // Macros: una por comando, con ^C^C_ y espacio final (Intro), nombre y ayuda
            var macros = grp.Element("MacroGroup").Elements("MenuMacro").ToList();
            var all = panels.SelectMany(x => x.Buttons).ToList();
            Check(macros.Count == all.Count, "macros: " + macros.Count + " (esperadas " + all.Count + ")");
            var byUid = new Dictionary<string, XElement>();
            foreach (var m in macros) byUid[(string)m.Attribute("UID")] = m;
            Check(byUid.Count == macros.Count, "UIDs de macro repetidos");
            foreach (var b in all)
            {
                var m = macros.FirstOrDefault(e => (string)e.Element("Macro").Element("Command") == "^C^C_" + b.Cmd + " ");
                Check(m != null, "falta la macro de " + b.Cmd);
                if (m == null) continue;
                Check((string)m.Element("Macro").Element("Name") == b.Text, "nombre de la macro de " + b.Cmd);
                string help = (string)m.Element("Macro").Element("HelpString");
                Check(help != null && help.Contains(b.Cmd) && help.Contains(b.Tip), "ayuda de la macro de " + b.Cmd + ": " + help);
            }

            // Menús: raíz «IM-Terra» con un submenú por panel, en orden; cada referencia resuelve
            var pops = grp.Element("MenuRoot").Element("PopMenuRoot").Elements("PopMenu").ToList();
            Check(pops.Count == panels.Count + 1, "menús: " + pops.Count + " (esperados " + (panels.Count + 1) + ")");
            var popByUid = new Dictionary<string, XElement>();
            foreach (var m in pops) popByUid[(string)m.Attribute("UID")] = m;
            Check(popByUid.Count == pops.Count, "UIDs de menú repetidos");
            Check(popByUid.Keys.All(k => !byUid.ContainsKey(k)), "un UID de menú coincide con uno de macro");
            var top = pops.First();
            Check((string)top.Element("Name") == "IM-Terra", "nombre del menú raíz: " + (string)top.Element("Name"));
            Check(top.Elements("Alias").Any(a => (string)a == "IMTERRA"), "alias IMTERRA del menú raíz");
            var refs = top.Elements("PopMenuRef").ToList();
            Check(refs.Count == panels.Count, "submenús en el raíz: " + refs.Count);
            for (int i = 0; i < Math.Min(refs.Count, panels.Count); i++)
            {
                string uid = (string)refs[i].Attribute("pUID");
                Check(popByUid.ContainsKey(uid), "PopMenuRef sin menú: " + uid);
                if (!popByUid.ContainsKey(uid)) continue;
                var sub = popByUid[uid];
                Check((string)sub.Element("Name") == panels[i].Title, "submenú " + i + ": " + (string)sub.Element("Name"));
                var items = sub.Elements("PopMenuItem").ToList();
                Check(items.Count == panels[i].Buttons.Count, "entradas de " + panels[i].Title + ": " + items.Count);
                for (int k = 0; k < Math.Min(items.Count, panels[i].Buttons.Count); k++)
                {
                    var b = panels[i].Buttons[k];
                    Check((string)items[k].Element("NameRef") == b.Text, "entrada " + panels[i].Title + "/" + k + ": " + (string)items[k].Element("NameRef"));
                    string mid = (string)items[k].Element("MenuItem").Element("MacroRef").Attribute("MenuMacroID");
                    Check(byUid.ContainsKey(mid) && (string)byUid[mid].Element("Macro").Element("Command") == "^C^C_" + b.Cmd + " ", "MacroRef de " + b.Cmd + " no resuelve a su macro");
                }
            }

            // Escapado: caracteres especiales y acentos ida y vuelta, y otro título de raíz
            var rare = new List<CommandPanel> { new CommandPanel { Title = "Año <1> \"x\"", Large = 1,
                Buttons = new List<CommandButton> { new CommandButton { Text = "Información <ñ> \"q\"", Cmd = "ITRARO", Tip = "a<b>c \"d\" e", Glyph = 1 } } } };
            var d2 = XDocument.Parse(MenuCui.Build(rare, "Otro menú"));
            var g2 = d2.Root.Element("MenuGroup");
            var p2 = g2.Element("MenuRoot").Element("PopMenuRoot").Elements("PopMenu").ToList();
            Check((string)p2[0].Element("Name") == "Otro menú" && (string)p2[1].Element("Name") == "Año <1> \"x\"", "escapado del título");
            Check((string)p2[1].Element("PopMenuItem").Element("NameRef") == "Información <ñ> \"q\"", "escapado del texto");
            Check(((string)g2.Element("MacroGroup").Element("MenuMacro").Element("Macro").Element("HelpString")).Contains("a<b>c \"d\" e"), "escapado de la ayuda");
        }
    }
}
