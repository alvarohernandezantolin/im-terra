using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Orden completo de la tabla, para escribir un <c>Order</c> guardado como lo dejaría el cuadro.</summary>
        static List<TabLayout> DefaultOrder()
        {
            return CommandTable.Tabs.Select(t => new TabLayout { Id = t.Id, Panels = t.Panels.Select(p => p.Title).ToList() }).ToList();
        }

        static string Ids(IEnumerable<CommandTab> tabs) { return string.Join(",", tabs.Select(t => t.Id)); }
        static string Titles(CommandTab t) { return t == null ? "(no está)" : string.Join(",", t.Panels.Select(p => p.Title)); }

        /// <summary>
        /// Spec 065, T7.1 (RF-13, RF-14, RF-17): orden de pestañas y paneles a gusto del usuario y su mezcla con la tabla
        /// (<see cref="MenuLayout.Arrange"/>): sin orden, la tabla; pestañas y paneles movidos; nombres desconocidos o repetidos;
        /// pestañas y paneles nuevos en su sitio por defecto; pestaña vaciada; ida y vuelta por XML.
        /// </summary>
        static void TestMenuOrder()
        {
            var tabs = CommandTable.Tabs;
            var o0 = new MenuOptions();
            Check(o0.Order != null && o0.Order.Count == 0 && o0.BarOrder != null && o0.BarOrder.Count == 0, "por defecto, sin orden propio");

            // Sin orden: la tabla tal cual (mismos paneles, mismos objetos)
            var a0 = MenuLayout.Arrange(o0, tabs);
            Check(Ids(a0) == Ids(tabs), "sin orden: pestañas de la tabla, " + Ids(a0));
            for (int i = 0; i < tabs.Count; i++) Check(a0[i].Panels.SequenceEqual(tabs[i].Panels), "sin orden: paneles de " + tabs[i].Id);
            Check(MenuLayout.Arrange(new MenuOptions(), tabs).Sum(t => t.Panels.Count) == CommandTable.Panels.Count, "sin orden: todos los paneles");

            // RF-13: pestañas en otro orden
            var o1 = new MenuOptions { Order = DefaultOrder() };
            o1.Order.Reverse();
            var a1 = MenuLayout.Arrange(o1, tabs);
            Check(Ids(a1) == Ids(tabs.Reverse()), "pestañas al revés: " + Ids(a1));
            Check(Ids(MenuLayout.VisibleTabs(o1, tabs)) == Ids(tabs.Reverse()), "VisibleTabs sigue el orden: " + Ids(MenuLayout.VisibleTabs(o1, tabs)));

            // RF-14: paneles en otro orden dentro de su pestaña, y un panel llevado a otra pestaña
            var o2 = new MenuOptions { Order = DefaultOrder() };
            var sup = o2.Order.First(t => t.Id == "ITCP_TAB_SUP");
            sup.Panels.Reverse();
            sup.Panels.Remove("Mallas");
            o2.Order.First(t => t.Id == "ITCP_TAB").Panels.Add("Mallas");
            var a2 = MenuLayout.Arrange(o2, tabs);
            var sup2 = a2.First(t => t.Id == "ITCP_TAB_SUP");
            var expSup = tabs.First(t => t.Id == "ITCP_TAB_SUP").Panels.Select(p => p.Title).Where(x => x != "Mallas").Reverse();
            Check(sup2.Panels.Select(p => p.Title).SequenceEqual(expSup), "Superficies al revés y sin Mallas: " + Titles(sup2));
            var main2 = a2.First(t => t.Id == "ITCP_TAB");
            Check(main2.Panels.Last().Title == "Mallas", "Mallas al final de IM-Terra: " + Titles(main2));
            Check(a2.Sum(t => t.Panels.Count) == CommandTable.Panels.Count && a2.SelectMany(t => t.Panels).Distinct().Count() == CommandTable.Panels.Count,
                  "cada panel una sola vez");
            Check(a2.First(t => t.Id == "ITCP_TAB").Panels.Last() == CommandTable.Panels.First(p => p.Title == "Mallas"), "el panel es el de la tabla");
            // Ocultar sigue funcionando con el panel movido
            o2.HiddenPanels.Add("Mallas");
            Check(MenuLayout.VisibleTabs(o2, tabs).SelectMany(t => t.Panels).All(p => p.Title != "Mallas"), "Mallas movido y oculto no se ve");

            // RF-17: nombres desconocidos y repeticiones se ignoran, sin perder el resto
            var o3 = new MenuOptions { Order = DefaultOrder() };
            o3.Order.Insert(0, new TabLayout { Id = "ITCP_TAB_QUE_NO_EXISTE", Panels = new List<string> { "Mallas" } });
            o3.Order.Add(new TabLayout { Id = "itcp_tab_sup", Panels = new List<string> { "Panel quitado" } });
            o3.Order.First(t => t.Id == "ITCP_TAB").Panels.Insert(0, "Panel quitado");
            o3.Order.First(t => t.Id == "ITCP_TAB").Panels.Add("Puntos");
            var a3 = MenuLayout.Arrange(o3, tabs);
            Check(Ids(a3) == Ids(tabs), "desconocidos y repetidos: pestañas " + Ids(a3));
            for (int i = 0; i < tabs.Count; i++) Check(a3[i].Panels.SequenceEqual(tabs[i].Panels), "desconocidos y repetidos: paneles de " + tabs[i].Id + ": " + Titles(a3[i]));

            // RF-17: pestaña nueva (no está en lo guardado): detrás de la que la precede por defecto
            var o4 = new MenuOptions { Order = DefaultOrder() };
            o4.Order.RemoveAll(t => t.Id == "ITCP_TAB_HOJAS");
            var vol = o4.Order.First(t => t.Id == "ITCP_TAB_VOL");
            o4.Order.Remove(vol); o4.Order.Insert(0, vol);
            var a4 = MenuLayout.Arrange(o4, tabs);
            var prevHojas = tabs[tabs.ToList().FindIndex(t => t.Id == "ITCP_TAB_HOJAS") - 1].Id;
            int iH = a4.ToList().FindIndex(t => t.Id == "ITCP_TAB_HOJAS"), iP = a4.ToList().FindIndex(t => t.Id == prevHojas);
            Check(iH >= 0 && iH == iP + 1, "pestaña nueva detrás de " + prevHojas + ": " + Ids(a4));
            Check(a4.First(t => t.Id == "ITCP_TAB_HOJAS").Panels.SequenceEqual(tabs.First(t => t.Id == "ITCP_TAB_HOJAS").Panels), "pestaña nueva con sus paneles");

            // RF-17: panel nuevo: en su pestaña, detrás del anterior por defecto que esté allí
            var supDef = tabs.First(t => t.Id == "ITCP_TAB_SUP").Panels.Select(p => p.Title).ToList();
            string newcomer = supDef[2], before = supDef[1];
            var o5 = new MenuOptions { Order = DefaultOrder() };
            var sup5 = o5.Order.First(t => t.Id == "ITCP_TAB_SUP");
            sup5.Panels.Remove(newcomer);
            sup5.Panels.Reverse();
            var t5 = MenuLayout.Arrange(o5, tabs).First(t => t.Id == "ITCP_TAB_SUP").Panels.Select(p => p.Title).ToList();
            Check(t5.IndexOf(newcomer) == t5.IndexOf(before) + 1, "panel nuevo «" + newcomer + "» detrás de «" + before + "»: " + string.Join(",", t5));
            // ... y si el primero de su pestaña es el nuevo, al principio
            var o5b = new MenuOptions { Order = DefaultOrder() };
            o5b.Order.First(t => t.Id == "ITCP_TAB_SUP").Panels.Remove(supDef[0]);
            var t5b = MenuLayout.Arrange(o5b, tabs).First(t => t.Id == "ITCP_TAB_SUP").Panels.Select(p => p.Title).ToList();
            Check(t5b.SequenceEqual(supDef), "panel nuevo que va el primero: " + string.Join(",", t5b));

            // RF-14: una pestaña que se queda sin paneles sigue en el orden, pero no se construye
            var o6 = new MenuOptions { Order = DefaultOrder() };
            var hojas = o6.Order.First(t => t.Id == "ITCP_TAB_HOJAS");
            o6.Order.First(t => t.Id == "ITCP_TAB").Panels.AddRange(hojas.Panels);
            hojas.Panels.Clear();
            var a6 = MenuLayout.Arrange(o6, tabs);
            Check(a6.Any(t => t.Id == "ITCP_TAB_HOJAS" && t.Panels.Count == 0), "Hojas vacía sigue en el orden");
            Check(MenuLayout.VisibleTabs(o6, tabs).All(t => t.Id != "ITCP_TAB_HOJAS"), "Hojas vacía no se construye");
            Check(MenuLayout.CanAccept(o6, tabs), "con una pestaña vacía se puede aceptar");

            // RF-17: ida y vuelta por XML, y config.xml anterior sin orden
            var o7 = new MenuOptions { Order = DefaultOrder() };
            o7.Order.Reverse();
            o7.Order[0].Panels.Reverse();
            o7.BarOrder.AddRange(new[] { "Superficies", "Proyecto" });
            var b7 = RoundTrip(new MenuConfigProbe { Menu = o7 }).Menu;
            Check(Ids(MenuLayout.Arrange(b7, tabs)) == Ids(MenuLayout.Arrange(o7, tabs)), "ida y vuelta: pestañas");
            Check(b7.Order[0].Id == o7.Order[0].Id && b7.Order[0].Panels.SequenceEqual(o7.Order[0].Panels), "ida y vuelta: paneles");
            Check(b7.BarOrder.SequenceEqual(new[] { "Superficies", "Proyecto" }), "ida y vuelta: barra");
            var old = FromXml("<MenuConfigProbe><Menu><ShowMenuBar>false</ShowMenuBar></Menu></MenuConfigProbe>").Menu;
            Check(old.Order.Count == 0 && old.BarOrder.Count == 0 && Ids(MenuLayout.Arrange(old, tabs)) == Ids(tabs), "config.xml anterior: orden por defecto");
            // Como lo guarda el cuadro: la pestaña con todos sus paneles («Viales» el primero)
            var secTitles = tabs.First(t => t.Id == "ITCP_TAB_SEC").Panels.Select(p => p.Title).Where(x => x != "Viales").ToList();
            secTitles.Insert(0, "Viales");
            var xml = FromXml("<MenuConfigProbe><Menu><Order><TabLayout Id=\"ITCP_TAB_SEC\"><Panels>"
                + string.Concat(secTitles.Select(x => "<string>" + x + "</string>")) + "</Panels></TabLayout></Order></Menu></MenuConfigProbe>").Menu;
            var ax = MenuLayout.Arrange(xml, tabs);
            Check(ax.First(t => t.Id == "ITCP_TAB_SEC").Panels[0].Title == "Viales", "XML escrito a mano: Viales primero en Secciones (" + Titles(ax.First(t => t.Id == "ITCP_TAB_SEC")) + ")");
        }

        static string Top(MenuNode root) { return string.Join(",", root.Children.Where(c => c.Kind == MenuKind.Submenu).Select(c => c.Text)); }

        /// <summary>Forma del primer nivel: «S» por cada submenú, «~» por separador y el texto de las entradas sueltas.</summary>
        static string Shape(MenuNode root)
        {
            return string.Join("|", root.Children.Select(c => c.Kind == MenuKind.Submenu ? "S" : c.Kind == MenuKind.Separator ? "~" : c.Text));
        }

        /// <summary>
        /// Spec 065, T7.2 (RF-15, RF-17, D-8 a): orden propio de los submenús de primer nivel del menú «IM-Terra» de la barra
        /// (<see cref="BarMenu.Arrange"/>). Los submenús cambian de puesto con las entradas sueltas que llevan pegadas detrás
        /// («Perfil Rápido»); los separadores y las entradas sueltas tras un separador no se mueven; dentro, nada cambia.
        /// </summary>
        static void TestBarOrder()
        {
            var tree = BarMenu.Tree(CommandTable.Panels);
            var subs = tree.Children.Where(c => c.Kind == MenuKind.Submenu).Select(c => c.Text).ToList();

            // Sin orden: el mismo menú
            var a0 = BarMenu.Arrange(tree, new List<string>());
            Check(Shape(a0) == Shape(tree) && Top(a0) == Top(tree), "sin orden: el mismo primer nivel");
            Check(BarMenu.Arrange(tree, null).Children.SequenceEqual(tree.Children), "sin orden (null): las mismas entradas");

            // Un orden completo al revés
            var rev = subs.AsEnumerable().Reverse().ToList();
            var a1 = BarMenu.Arrange(tree, rev);
            Check(Top(a1) == string.Join(",", rev), "al revés: " + Top(a1));
            Check(a1.Children.First(c => c.Kind == MenuKind.Submenu).Text == BarMenu.OwnTitle, "al revés: «Propios de IM-Terra» el primero");
            // Los separadores y las entradas sueltas tras un separador siguen en su sitio; «Perfil Rápido» va con su submenú
            Check(Shape(a1).Replace("|Perfil Rápido", "") == Shape(tree).Replace("|Perfil Rápido", ""), "separadores en su sitio:\n" + Shape(a1) + "\n" + Shape(tree));
            int iC = a1.Children.FindIndex(c => c.Text == "Curvado/Cartografía");
            Check(iC >= 0 && a1.Children[iC + 1].Text == "Perfil Rápido", "«Perfil Rápido» detrás de «Curvado/Cartografía»");
            Check(a1.Children.Any(c => c.Text.StartsWith("Visión")) && a1.Children.Any(c => c.Text == "Acerca de IM-Terra..."), "«Visión» y «Acerca de» siguen en el menú");
            Check(a1.Children.FindIndex(c => c.Text.StartsWith("Visión")) == tree.Children.FindIndex(c => c.Text.StartsWith("Visión")), "«Visión» en su puesto");

            // Nada se pierde ni se repite; dentro de cada submenú, lo mismo (los mismos nodos)
            Check(a1.All().Count() == tree.All().Count(), "mismo número de entradas: " + a1.All().Count() + " / " + tree.All().Count());
            Check(a1.All().Where(n => n.Cmd.Length > 0).Select(n => n.Cmd).OrderBy(x => x).SequenceEqual(tree.All().Where(n => n.Cmd.Length > 0).Select(n => n.Cmd).OrderBy(x => x)), "mismas órdenes");
            foreach (var s in tree.Children.Where(c => c.Kind == MenuKind.Submenu))
                Check(a1.Children.Contains(s), "el submenú «" + s.Text + "» es el mismo nodo");
            Check(Top(tree) == string.Join(",", subs), "el árbol original no cambia");

            // Orden a medias, desconocidos y repetidos (RF-17): lo nombrado primero, lo demás detrás de su anterior por defecto
            var part = new List<string> { "Superficies", "submenú que ya no existe", "proyecto", "Superficies" };
            var a2 = BarMenu.Arrange(tree, part);
            var exp = MenuLayout.Merge(part, subs);
            Check(Top(a2) == string.Join(",", exp), "a medias: " + Top(a2) + " (esperado " + string.Join(",", exp) + ")");
            // Lo no nombrado sigue a su anterior por defecto: «Mallas» detrás de «Superficies», «Topografía» detrás de «Proyecto»
            Check(exp[0] == "Superficies" && exp.IndexOf("Topografía") == exp.IndexOf("Proyecto") + 1 && exp.Count == subs.Count,
                  "a medias: " + string.Join(",", exp));
        }

        /// <summary>
        /// Spec 065, T7.3 (RF-16, RF-18): mover pestañas, paneles y submenús de la barra con <see cref="MenuEdit"/>, sin perder el
        /// orden al ocultar o mostrar, con la regla de RF-8, «Restablecer», el resumen y la opción <c>Orden</c> de <c>-ITMENU</c>.
        /// </summary>
        static void TestMenuOrderEdit()
        {
            var tabs = CommandTable.Tabs;
            var tree = BarMenu.Tree(CommandTable.Panels);
            var bar = tree.Children.Where(c => c.Kind == MenuKind.Submenu).Select(c => c.Text).ToList();

            // Ocultar o mostrar no pierde el orden (las copias internas lo llevan)
            var o = new MenuOptions { Order = DefaultOrder() };
            o.Order.Reverse();
            o.BarOrder.AddRange(new[] { "Superficies", "Proyecto" });
            Check(MenuEdit.SetTab(o, "vol", false, tabs) == null && MenuEdit.SetPanel(o, "Mallas", false, tabs) == null, "ocultar");
            Check(Ids(MenuLayout.Arrange(o, tabs)) == Ids(tabs.Reverse()), "ocultar no pierde el orden de pestañas: " + Ids(MenuLayout.Arrange(o, tabs)));
            Check(o.BarOrder.SequenceEqual(new[] { "Superficies", "Proyecto" }), "ocultar no pierde el orden de la barra");

            // Pestañas (RF-13): posición 0 = la primera; fuera de rango se ajusta; desconocida, mensaje
            var t = new MenuOptions();
            Check(MenuEdit.MoveTab(t, tabs, "hojas", 0) == null, "mover Hojas");
            var at = MenuLayout.Arrange(t, tabs);
            Check(at[0].Id == "ITCP_TAB_HOJAS" && at.Count == tabs.Count, "Hojas la primera: " + Ids(at));
            Check(t.Order.Count == tabs.Count && t.Order.Sum(x => x.Panels.Count) == CommandTable.Panels.Count, "se guarda el orden completo");
            Check(MenuEdit.TabIndex(t, tabs, "ITCP_TAB_HOJAS") == 0 && MenuEdit.TabIndex(t, tabs, "ITCP_TAB") == 1, "posiciones de las pestañas");
            Check(MenuEdit.MoveTab(t, tabs, "hojas", 99) == null && MenuLayout.Arrange(t, tabs).Last().Id == "ITCP_TAB_HOJAS", "posición 99: la última");
            string e = MenuEdit.MoveTab(t, tabs, "No existe", 0);
            Check(e != null && e.Contains("ITCP_TAB_SUP"), "pestaña desconocida: " + e);

            // Paneles (RF-14): dentro de su pestaña y a otra
            var p = new MenuOptions();
            Check(MenuEdit.MovePanel(p, tabs, "Ayuda", null, 0) == null, "Ayuda la primera de su pestaña");
            var main = MenuLayout.Arrange(p, tabs).First(x => x.Id == "ITCP_TAB");
            Check(main.Panels[0].Title == "Ayuda" && main.Panels.Count == tabs.First(x => x.Id == "ITCP_TAB").Panels.Count, "IM-Terra: " + Titles(main));
            Check(MenuEdit.MovePanel(p, tabs, "mallas", "IM-Terra", int.MaxValue) == null, "Mallas a IM-Terra, al final");
            var a = MenuLayout.Arrange(p, tabs);
            Check(a.First(x => x.Id == "ITCP_TAB").Panels.Last().Title == "Mallas" && a.First(x => x.Id == "ITCP_TAB_SUP").Panels.All(x => x.Title != "Mallas"), "Mallas en IM-Terra");
            var place = MenuEdit.PanelPlace(p, tabs, "Mallas");
            Check(place != null && place.Item1 == "ITCP_TAB" && place.Item2 == a.First(x => x.Id == "ITCP_TAB").Panels.Count - 1, "sitio de Mallas");
            Check(a.First(x => x.Id == "ITCP_TAB").Panels[0].Title == "Ayuda", "mover otro panel no deshace lo anterior");
            e = MenuEdit.MovePanel(p, tabs, "Mallas", "No existe", 0);
            Check(e != null && e.Contains("ITCP_TAB_SUP"), "pestaña de destino desconocida: " + e);
            e = MenuEdit.MovePanel(p, tabs, "Panel que no existe", null, 0);
            Check(e != null && e.Contains("Mallas"), "panel desconocido: " + e);

            // RF-8: llevar el último panel visible a una pestaña oculta no se permite y no cambia nada
            var r = new MenuOptions { ShowMenuBar = false };
            r.HiddenTabs.AddRange(tabs.Where(x => x.Id != "ITCP_TAB").Select(x => x.Id));
            r.HiddenPanels.AddRange(tabs.First(x => x.Id == "ITCP_TAB").Panels.Where(x => x.Title != "Puntos").Select(x => x.Title));
            Check(MenuEdit.MovePanel(r, tabs, "Puntos", "hojas", 0) == MenuEdit.NothingVisible, "RF-8 al mover");
            Check(r.Order.Count == 0, "RF-8: el orden no cambia");

            // Barra (RF-15): se guarda completa
            var b = new MenuOptions();
            Check(MenuEdit.MoveBar(b, bar, "superficies", 0) == null, "Superficies la primera de la barra");
            Check(b.BarOrder.Count == bar.Count && b.BarOrder[0] == "Superficies", "barra: " + string.Join(",", b.BarOrder));
            Check(Top(BarMenu.Arrange(tree, b.BarOrder)).StartsWith("Superficies,Proyecto,"), "el menú sigue el orden: " + Top(BarMenu.Arrange(tree, b.BarOrder)));
            Check(MenuEdit.BarTitles(b, bar).SequenceEqual(b.BarOrder) && MenuEdit.BarTitles(new MenuOptions(), bar).SequenceEqual(bar), "lista de la barra");
            e = MenuEdit.MoveBar(b, bar, "No existe", 0);
            Check(e != null && e.Contains("Proyecto"), "submenú desconocido: " + e);

            // Resumen (RF-16) y Restablecer
            var d = new MenuOptions();
            MenuEdit.MoveTab(d, tabs, "hojas", 0);
            MenuEdit.MoveBar(d, bar, "superficies", 0);
            string sd = MenuEdit.Describe(d, tabs);
            var lines = sd.Split('\n').Where(x => x.StartsWith("  ")).ToList();
            Check(lines[0].Contains("IM-Terra Hojas"), "el resumen sigue el orden: " + sd);
            Check(sd.Contains("orden propio") && sd.Contains("Superficies"), "el resumen dice el orden de la barra: " + sd);
            Check(!MenuEdit.Describe(new MenuOptions(), tabs).Contains("orden propio"), "sin orden propio no lo dice");
            MenuEdit.Reset(d);
            Check(d.Order.Count == 0 && d.BarOrder.Count == 0, "Restablecer quita el orden");

            // -ITMENU, opción Orden (RF-18): Hojas la primera, Mallas al final de IM-Terra, Superficies la primera de la barra
            var c = new MenuOptions();
            var said = new List<string>();
            bool changed = MenuEdit.CommandLine(c, tabs,
                Script("Orden", "Pestana", "Orden", "Panel", "Orden", "Barra", "Salir"),
                Texts("hojas", "1", "mallas", "IM-Terra", "", "superficies", "1"), said.Add, bar);
            var ac = MenuLayout.Arrange(c, tabs);
            Check(changed, "-ITMENU Orden: hubo cambios");
            Check(ac[0].Id == "ITCP_TAB_HOJAS", "-ITMENU: Hojas la primera: " + Ids(ac));
            Check(ac.First(x => x.Id == "ITCP_TAB").Panels.Last().Title == "Mallas", "-ITMENU: Mallas al final de IM-Terra");
            Check(c.BarOrder.Count > 0 && c.BarOrder[0] == "Superficies", "-ITMENU: Superficies la primera de la barra");
            // Posición no válida o vacía en una pestaña: no cambia nada
            var c2 = new MenuOptions();
            said.Clear();
            MenuEdit.CommandLine(c2, tabs, Script("Orden", "Pestana", "Salir"), Texts("hojas", "cero"), said.Add, bar);
            Check(c2.Order.Count == 0 && said.Any(x => x.Contains("posición")), "posición no válida: " + string.Join(" / ", said));
            // Sin la lista de la barra (BricsCAD sin menú): lo explica
            said.Clear();
            MenuEdit.CommandLine(new MenuOptions(), tabs, Script("Orden", "Barra", "Salir"), Texts(), said.Add);
            Check(said.Any(x => x.Contains("barra")), "sin lista de la barra: " + string.Join(" / ", said));
        }
    }
}
