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
            string[] titles = { "Puntos", "Edición de puntos", "Superficies", "Líneas de rotura", "Curvado", "Perfiles", "Volúmenes", "Diagrama de masas", "Superficies del trabajo", "Movimientos de tierras", "Mapas", "Mallas", "Curvas", "Transformaciones", "Bases", "Replanteo", "Ejes", "Crear y editar ejes", "Acotar y rotular ejes", "Utilidades de ejes", "Alineaciones", "Dibujar alineaciones", "Editar alineaciones", "Rasantes", "Secciones", "Peraltes", "Segmentos", "Transversales", "Hojas", "Utilidades", "Viales", "Infraestructuras", "Imágenes", "Presentación", "Ayuda" };
            int[] counts = { 8, 31, 18, 18, 6, 29, 1, 1, 2, 5, 8, 11, 14, 6, 10, 6, 7, 11, 4, 6, 6, 15, 13, 13, 4, 5, 29, 33, 6, 5, 3, 2, 6, 3, 3 };  // Ayuda: 3 con ITMENU (spec 065, T5.3)
            int[] large = { 3, 4, 3, 3, 4, 2, 1, 1, 2, 3, 3, 3, 3, 3, 3, 2, 3, 3, 3, 3, 3, 1, 1, 3, 3, 3, 3, 3, 3, 3, 3, 2, 2, 2, 1 };
            Check(p.Count == titles.Length, "paneles: " + p.Count + " (esperados " + titles.Length + ")");
            for (int i = 0; i < Math.Min(p.Count, titles.Length); i++)
            {
                Check(p[i].Title == titles[i], "panel " + i + ": «" + p[i].Title + "» (esperado «" + titles[i] + "»)");
                Check(p[i].Buttons.Count == counts[i], "botones de " + titles[i] + ": " + p[i].Buttons.Count + " (esperados " + counts[i] + ")");
                Check(p[i].Large == large[i], "botones grandes de " + titles[i] + ": " + p[i].Large + " (esperados " + large[i] + ")");
                Check(p[i].Large >= 1 && p[i].Large <= p[i].Buttons.Count, "grandes dentro del rango en " + titles[i]);
            }
            var all = p.SelectMany(x => x.Buttons).ToList();
            Check(all.Count == 348, "total de botones: " + all.Count + " (esperados 348)");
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

            // Macros: una por orden de IM-Terra (todas las de la tabla), una por orden del CAD y una por entrada pendiente
            var macros = grp.Element("MacroGroup").Elements("MenuMacro").ToList();
            var all = panels.SelectMany(x => x.Buttons).ToList();
            var tree = BarMenu.Tree(panels);
            var byUid = new Dictionary<string, XElement>();
            foreach (var m in macros) byUid[(string)m.Attribute("UID")] = m;
            Check(byUid.Count == macros.Count, "UIDs de macro repetidos");
            foreach (var b in all)
            {
                XElement m;
                Check(byUid.TryGetValue("IT_M_" + b.Cmd, out m), "falta la macro de " + b.Cmd);
                if (m == null) continue;
                Check((string)m.Element("Macro").Element("Command") == "^C^C_" + b.Cmd + " ", "orden de la macro de " + b.Cmd);
                Check((string)m.Element("Macro").Element("Name") == b.Text, "nombre de la macro de " + b.Cmd);
                string help = (string)m.Element("Macro").Element("HelpString");
                Check(help != null && help.Contains(b.Cmd) && help.Contains(b.Tip), "ayuda de la macro de " + b.Cmd + ": " + help);
            }
            int pending = tree.All().Count(n => n.Kind == MenuKind.Pending || n.Kind == MenuKind.NotApplicable);
            int native = tree.All().Where(n => n.Kind == MenuKind.Native).Select(n => n.Cmd).Distinct().Count();
            Check(macros.Count == all.Count + pending + native + 1, "macros: " + macros.Count + " (esperadas " + all.Count + " + " + pending + " + " + native + " + la de pendientes)");
            Check(macros.Count(m => ((string)m.Element("Macro").Element("Command")).StartsWith("^C^C_ITNODISPONIBLE P")) == pending, "una macro de aviso por entrada pendiente o que no aplica");

            // Menús: raíz «IM-Terra» y el árbol anidado; cada referencia resuelve y cada submenú sale una vez
            var pops = grp.Element("MenuRoot").Element("PopMenuRoot").Elements("PopMenu").ToList();
            Check(pops.Count == tree.All().Count(n => n.Kind == MenuKind.Submenu) + 1, "menús: " + pops.Count);
            var popByUid = new Dictionary<string, XElement>();
            foreach (var m in pops) popByUid[(string)m.Attribute("UID")] = m;
            Check(popByUid.Count == pops.Count && popByUid.Keys.All(k => !byUid.ContainsKey(k)), "UIDs de menú repetidos o iguales a una macro");
            var top = pops.First();
            Check((string)top.Element("Name") == "IM-Terra", "nombre del menú raíz: " + (string)top.Element("Name"));
            Check(top.Elements("Alias").Any(x => (string)x == "IMTERRA"), "alias IMTERRA del menú raíz");
            var seen = new HashSet<string>();
            Action<XElement, MenuNode> walk = null;
            walk = (pop, node) =>
            {
                var kids = pop.Elements().Where(e => e.Name.LocalName == "PopMenuItem" || e.Name.LocalName == "PopMenuRef").ToList();
                Check(kids.Count == node.Children.Count, "entradas de " + node.Text + ": " + kids.Count + " / " + node.Children.Count);
                for (int k = 0; k < Math.Min(kids.Count, node.Children.Count); k++)
                {
                    var n = node.Children[k]; var e = kids[k];
                    if (n.Kind == MenuKind.Separator) Check(e.Name.LocalName == "PopMenuItem" && (string)e.Attribute("IsSeparator") == "true", "separador en " + node.Text);
                    else if (n.Kind == MenuKind.Submenu)
                    {
                        string uid = (string)e.Attribute("pUID");
                        Check(e.Name.LocalName == "PopMenuRef" && uid != null && popByUid.ContainsKey(uid) && seen.Add(uid), "submenú " + n.Text);
                        if (uid != null && popByUid.ContainsKey(uid)) { Check((string)popByUid[uid].Element("Name") == n.Text, "nombre del submenú " + n.Text); walk(popByUid[uid], n); }
                    }
                    else
                    {
                        Check((string)e.Element("NameRef") == n.Label, "entrada " + node.Text + "/" + k + ": " + (string)e.Element("NameRef"));
                        string mid = (string)e.Element("MenuItem").Element("MacroRef").Attribute("MenuMacroID");
                        Check(byUid.ContainsKey(mid), "MacroRef de " + n.Text + " no resuelve");
                    }
                }
            };
            walk(top, tree);

            // Escapado: caracteres especiales y acentos ida y vuelta, y otro título de raíz
            var rare = new List<CommandPanel> { new CommandPanel { Title = "Año <1> \"x\"", Large = 1,
                Buttons = new List<CommandButton> { new CommandButton { Text = "Información <ñ> \"q\"", Cmd = "ITRARO", Tip = "a<b>c \"d\" e", Glyph = 1 } } } };
            var rareTree = new MenuNode { Kind = MenuKind.Submenu, Text = "r" };
            var rareSub = new MenuNode { Kind = MenuKind.Submenu, Text = "Año <1> \"x\"" };
            rareSub.Children.Add(new MenuNode { Kind = MenuKind.Command, Text = "Información <ñ> \"q\"", Cmd = "ITRARO" });
            rareTree.Children.Add(rareSub);
            var d2 = XDocument.Parse(MenuCui.Build(rareTree, rare, "Otro menú"));
            var g2 = d2.Root.Element("MenuGroup");
            var p2 = g2.Element("MenuRoot").Element("PopMenuRoot").Elements("PopMenu").ToList();
            Check((string)p2[0].Element("Name") == "Otro menú" && (string)p2[1].Element("Name") == "Año <1> \"x\"", "escapado del título");
            Check((string)p2[1].Element("PopMenuItem").Element("NameRef") == "Información <ñ> \"q\"", "escapado del texto");
            Check(((string)g2.Element("MacroGroup").Element("MenuMacro").Element("Macro").Element("HelpString")).Contains("a<b>c \"d\" e"), "escapado de la ayuda");
        }

        /// <summary>Spec 045: el árbol del menú de la barra, las órdenes asignadas y el submenú de órdenes propias.</summary>
        static void TestBarMenu()
        {
            var panels = CommandTable.Panels;
            var refData = BarMenu.RefTree();
            var leaves = refData.All().Where(n => n.Kind != MenuKind.Submenu && n.Kind != MenuKind.Separator).ToList();
            Check(leaves.Count == 639, "639 entradas del menú de referencia (" + leaves.Count + ")");
            Check(refData.Children.Count(n => n.Kind == MenuKind.Submenu) == 25 && refData.Children.Where(n => n.Kind != MenuKind.Submenu && n.Kind != MenuKind.Separator).Select(n => n.Text).SequenceEqual(new[] { "Perfil Rápido", "Visión...", ("Acerca de " + RefProgram.FullName + "...") }),
                "25 submenús y las tres entradas sueltas");
            // toda orden asignada existe en la tabla
            var table = new HashSet<string>(panels.SelectMany(p => p.Buttons).Select(b => b.Cmd), StringComparer.OrdinalIgnoreCase);
            var unknown = leaves.Where(n => (n.Kind == MenuKind.Command || n.Kind == MenuKind.Partial) && !table.Contains(n.Cmd)).Select(n => n.Cmd).Distinct().ToList();
            Check(unknown.Count == 0, "órdenes asignadas que no existen: " + string.Join(", ", unknown));
            Check(leaves.Where(n => n.Kind == MenuKind.Native).All(n => new[] { "PROPERTIES", "MOVE", "ERASE", "U", "RENAME" }.Contains(n.Cmd)), "órdenes del CAD conocidas");
            // el menú que se carga: todas las órdenes de la tabla son accesibles
            var tree = BarMenu.Tree(panels);
            var reach = new HashSet<string>(tree.All().Where(n => n.Kind == MenuKind.Command || n.Kind == MenuKind.Partial).Select(n => n.Cmd), StringComparer.OrdinalIgnoreCase);
            var missing = table.Where(c => !reach.Contains(c)).ToList();
            Check(missing.Count == 0, "órdenes que no están en el menú: " + string.Join(", ", missing));
            var own = tree.Children.Last();
            Check(own.Text == BarMenu.OwnTitle && own.Children.Count > 0 && own.All().All(n => n.Kind != MenuKind.Pending), "al final, «Propios de IM-Terra»");
            Check(own.Children.Last().Cmd == BarMenu.PendingCommand, "con el resumen de lo que falta al final");
            Check(own.All().Where(n => n.Kind == MenuKind.Command).All(n => refData.All().All(m => !string.Equals(m.Cmd, n.Cmd, StringComparison.OrdinalIgnoreCase))), "en «Propios» solo las que el menú de referencia no tiene asignadas");
            Check(tree.All().Any(n => n.Text == "Acerca de IM-Terra...") && tree.All().All(n => n.Text != ("Acerca de " + RefProgram.FullName + "...")), "«Acerca de» de IM-Terra");
            // identificadores de las pendientes y su explicación
            var ids = tree.All().Where(n => n.Id.Length > 0).Select(n => n.Id).ToList();
            Check(ids.Count == ids.Distinct().Count() && ids.Count > 100, "identificadores únicos (" + ids.Count + ")");
            var geo = tree.All().First(n => n.Text == "Importar GML Catastro");
            Check(geo.Kind == MenuKind.Pending && geo.Label.EndsWith("(pendiente)") && BarMenu.Find(tree, geo.Id.ToLowerInvariant()) == geo, "pendiente con su marca");
            Check(BarMenu.Explain(geo).Contains("(en el menú de la barra: Parcelas") && BarMenu.Explain(geo).Contains("todavía no está"), "explicación con la ruta: " + BarMenu.Explain(geo));
            // spec 049: las cinco de edición de curvado, con su orden
            var edition = new[] { "Curvar Cotas Especiales...=ITCURVAESP", "Modificar Curvas=ITCVMODIFICAR", "Añadir Vertices=ITCVVERTICE", "Borrar Curvado=ITCVBORRAR", "Detectar Errores=ITCVERRORES" };
            foreach (string pair in edition)
            {
                var node = tree.All().First(n => n.Text == pair.Split('=')[0] && n.Path.EndsWith("Curvado/Cartografía"));
                Check(node.Kind == MenuKind.Command && node.Cmd == pair.Split('=')[1], pair + ": " + node.Kind + " " + node.Cmd);
            }
            // specs 050 y 051: las órdenes de líneas de rotura; solo queda Calcular Talud (052)
            var breaklines = new[]
            {
                "Punto más Cercano...=ITROTPUNTO", "Números de Punto...=ITROTNUM", "Intervalo...=ITROTINT", "Código...=ITROTCOD", "Línea de Contorno...=ITROTCONTORNO",
                "Islas...=ITROTISLAS", "Desplazada Paralela...=ITROTPARALELA", "Modificar Líneas=ITROTMODIFICAR", "Convertir a 2D...=ITROTDOSD",
                "Convertir a 3D...=ITROTTRESD", "Asignar Cotas de Superficie=ITROTCOTAS",
                "Importar...=ITROTIMPORTAR", "Verificar Líneas...=ITROTVERIFICAR", "Siguiente Error=ITROTSIGUIENTE", "Borrar Errores=ITROTBORRARERR", "Calcular Talud...=ITROTTALUD",
                "Margen de Localización=ITROTMARGEN", "Exportar...=ITROTEXPORTAR"
            };
            foreach (string pair in breaklines)
            {
                var node = tree.All().First(n => n.Text == pair.Split('=')[0] && n.Path.Contains("Líneas Rotura"));
                Check(node.Kind == MenuKind.Command && node.Cmd == pair.Split('=')[1], pair + ": " + node.Kind + " " + node.Cmd);
            }
            // spec 053: Puntos ▸ Crear Puntos
            foreach (string pair in new[] { "Convertir Atributos a Texto=ITPUNATRTXT", "Convertir Vértices de Superficie=ITPUNVERSUP", "Convertir Eje y Perfiles Transversales=ITPUNEJETRA", "Convertir Eje y Perfil Longitudinal=ITPUNEJELON", "Entrada de Puntos...=ITPUNENTRADA" })
            {
                var node = tree.All().First(n => n.Text == pair.Split('=')[0] && n.Path.Contains("Crear Puntos"));
                Check(node.Kind == MenuKind.Command && node.Cmd == pair.Split('=')[1], pair + ": " + node.Kind + " " + node.Cmd);
            }
            // spec 054: Puntos ▸ Modificar y localizar
            foreach (string pair in new[] { "Buscar Punto=ITPUNBUSCAR", "Abrir Hipervínculo=ITPUNHIPER", "Cambiar Escala...=ITPUNESCALA", "Cambiar Formato...=ITPUNFORMATO",
                "Cambiar Incertidumbres...=ITPUNINC", "Girar Puntos (3D)...=ITPUNGIRARTRESD", "Intercambio de Ejes=ITPUNEJES" })
            {
                var node = tree.All().First(n => n.Text == pair.Split('=')[0] && n.Path.StartsWith("Puntos"));
                Check(node.Kind == MenuKind.Command && node.Cmd == pair.Split('=')[1], pair + ": " + node.Kind + " " + node.Cmd);
            }
            // spec 055: Puntos ▸ Códigos y resto
            foreach (string pair in new[] { "Insertar Nube de Puntos...=ITPUNNUBE", "Rotular Puntos...=ITPUNROTULAR", "Clasificar Puntos por Niveles=ITPUNCLASIFICAR",
                "Asignar Códigos a partir de Polilíneas=ITPUNCODPOL", "Listado de Códigos Diferentes...=ITPUNCODDIF", "Comparación de puntos...=ITPUNCOMPARAR" })
            {
                var node = tree.All().First(n => n.Text == pair.Split('=')[0] && n.Path.StartsWith("Puntos"));
                Check(node.Kind == MenuKind.Command && node.Cmd == pair.Split('=')[1], pair + ": " + node.Kind + " " + node.Cmd);
            }
            // spec 056: Alineaciones ▸ Dibujo de elementos
            foreach (string pair in new[] { "Recta Aislada...=ITALINRECTA", "Recta entre curvas=ITALINRECTACURVAS", "Curva Aislada...=ITALINCURVA",
                "Curva por origen y centro=ITALINCURVACENTRO", "Curva por tres puntos=ITALINCURVATRESP", "Curva tangente a dos rectas o curvas=ITALINCURVATAN",
                "Clotoide Aislada...=ITALINCLOT", "Clotoide-Curva-Clotoide entre rectas=ITALINCLCURCL", "Clotoide-Clotoide entre rectas=ITALINCLCL",
                "Clotoide-Recta-Clotoide entre curvas=ITALINCLRECCL", "Clotoide-Clotoide entre curvas=ITALINCLCLCURVAS", "Clotoide entre dos curvas=ITALINCLCURVAS",
                "Tangente a Recta y Curva=ITALINCLTANCURVA", "Tangente a Recta y Punto Final=ITALINCLTANPUNTO", "Dibujar Alineaciones...=ITALINDIBUJAR" })
            {
                var node = tree.All().First(n => n.Text == pair.Split('=')[0] && n.Path.StartsWith("Alineaciones"));
                Check(node.Kind == MenuKind.Command && node.Cmd == pair.Split('=')[1], pair + ": " + node.Kind + " " + node.Cmd);
            }
            // spec 057: Alineaciones ▸ Edición y agrupación
            foreach (string pair in new[] { "Editar...=ITALINMODIFICAR", "Borrar=ITALINBORRAR", "Partir=ITALINPARTIR", "Unir=ITALINUNIR", "Copiar=ITALINCOPIAR",
                "Desplazar=ITALINDESPLAZAR", "Girar=ITALINGIRAR", "Sustituir=ITALINSUSTITUIR", "Adaptar a Rectas=ITALINADAPTAR", "Conectar Elementos=ITALINCONECTAR",
                "Agrupar Elementos=ITALINAGRUPAR", "Desagrupar Elementos=ITALINDESAGRUPAR", "Convertir a Eje...=ITALINEJE",
                // spec 058: Alineaciones ▸ Librería y editor tabular
                "Librería de Alineaciones...=ITALINLIBRERIA", "Calcular Alineaciones...=ITALINCALCULAR" })
            {
                var node = tree.All().First(n => n.Text == pair.Split('=')[0] && n.Path.StartsWith("Alineaciones"));
                Check(node.Kind == MenuKind.Command && node.Cmd == pair.Split('=')[1], pair + ": " + node.Kind + " " + node.Cmd);
            }
            Check(BarMenu.Explain(BarMenu.Find(tree, "P999999")).Contains("no está en el menú"), "identificador inexistente");
            Check(tree.All().First(n => n.Text == "Transferir Licencia...").Label.EndsWith("(no aplica)"), "las que no aplican");
            // mapa
            var map = BarMenu.Map(refData);
            Check(map.Count == 26 && map.Sum(c => c.Total) == 639, "mapa: 25 submenús y las sueltas suman 639 (" + map.Count + ", " + map.Sum(c => c.Total) + ")");
            var sup = map.First(c => c.Menu == "Superficies");
            Check(sup.Total == 40 && sup.Done + sup.Partial + sup.Native >= 30, "Superficies: " + sup.Done + "/" + sup.Partial + "/" + sup.Native + "/" + sup.Pending);
            var curvado = map.First(c => c.Menu == "Curvado/Cartografía");
            Check(curvado.Done == 20 && curvado.Pending == 0, "Curvado sin pendientes: " + curvado.Done + " hechas, " + curvado.Pending + " pendientes");
            var rot = map.First(c => c.Menu == "Líneas Rotura");
            Check(rot.Pending == 0 && rot.Partial == 0, "Líneas Rotura sin pendientes: " + rot.Done + "/" + rot.Partial + "/" + rot.Pending);
            var pun = map.First(c => c.Menu == "Puntos");
            Check(pun.Pending == 0 && pun.Partial == 0, "Puntos sin pendientes ni «en parte» (spec 055): " + pun.Done + "/" + pun.Partial + "/" + pun.Pending);
            Check(map.Sum(c => c.Done) == 376 && map.Sum(c => c.Partial) == 26 && map.Sum(c => c.Pending) == 192,
                "menú: " + map.Sum(c => c.Done) + " hechas, " + map.Sum(c => c.Partial) + " en parte, " + map.Sum(c => c.Pending) + " pendientes");
            Console.WriteLine("       " + BarMenu.Report(refData, false).Replace("\n", "\n       "));
            Check(ThrowsFormat(() => BarMenu.Parse(">A\n    B")), "sangrado incorrecto");

            // oráculo: el .cui de referencia, si está instalado
            string oracle = (@"C:\Program Files (x86)\" + RefProgram.Vendor + @"\" + RefProgram.Product25 + @"\Support\es\" + RefProgram.CodeLower + @"V250-BC.cui");
            if (!System.IO.File.Exists(oracle)) { Console.WriteLine("       (omitida la comparación: la instalación de referencia no está disponible)"); return; }
            var doc = XDocument.Load(oracle);
            var pops = doc.Descendants().Where(e => e.Name.LocalName == "PopMenu" && e.Attribute("UID") != null).ToDictionary(e => (string)e.Attribute("UID"));
            var rootPop = pops.Values.First(e => (string)e.Element("Name") == RefProgram.Product25);
            var theirs = new List<string>();
            Action<XElement, int> read = null;
            read = (pop, level) =>
            {
                foreach (var e in pop.Elements())
                {
                    if (e.Name.LocalName == "PopMenuRef") { var sub = pops[(string)e.Attribute("pUID")]; theirs.Add(level + ">" + ((string)sub.Element("Name")).Trim()); read(sub, level + 1); }
                    else if (e.Name.LocalName == "PopMenuItem")
                        theirs.Add((string)e.Attribute("IsSeparator") == "true" ? level + "~" : level + "-" + (((string)e.Element("NameRef")) ?? "").Trim());
                }
            };
            read(rootPop, 0);
            var mine = new List<string>();
            Action<MenuNode, int> list = null;
            list = (node, level) =>
            {
                foreach (var n in node.Children)
                {
                    if (n.Kind == MenuKind.Separator) mine.Add(level + "~");
                    else if (n.Kind == MenuKind.Submenu) { mine.Add(level + ">" + n.Text.Trim()); list(n, level + 1); }
                    else mine.Add(level + "-" + n.Text.Trim());
                }
            };
            list(refData, 0);
            int diff = 0;
            while (diff < Math.Min(mine.Count, theirs.Count) && mine[diff] == theirs[diff]) diff++;
            Console.WriteLine("       comparado con el .cui de referencia: {0} líneas suyas y {1} nuestras", theirs.Count, mine.Count);
            Check(diff == theirs.Count && diff == mine.Count, "mismo árbol que el de referencia; primera diferencia en la línea " + diff + ": «" + (diff < theirs.Count ? theirs[diff] : "(fin)") + "» frente a «" + (diff < mine.Count ? mine[diff] : "(fin)") + "»");
        }
    }
}
