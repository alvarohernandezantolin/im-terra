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
    }
}
