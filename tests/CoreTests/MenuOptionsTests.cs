using System;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>
    /// Imita a <c>AppSettings</c> (config.xml): otra sección cualquiera y la de los menús con su valor por defecto. Pública porque
    /// <c>XmlSerializer</c> solo trabaja con tipos públicos.
    /// </summary>
    public class MenuConfigProbe
    {
        public int Other { get; set; }
        public MenuOptions Menu { get; set; } = new MenuOptions();
    }

    static partial class Program
    {
        /// <summary>
        /// Spec 065, RF-4, RF-7, RF-8 y D-2: valores por defecto, ida y vuelta por XML, config.xml antiguo sin la sección,
        /// pestañas y paneles visibles, y la regla «no se puede ocultar todo».
        /// </summary>
        static void TestMenuOptions()
        {
            var tabs = CommandTable.Tabs;

            // D-2: en un puesto nuevo se ven la cinta y el menú de la barra, sin nada oculto
            var d = new MenuOptions();
            Check(d.ShowRibbon, "por defecto la cinta debe verse (D-2)");
            Check(d.ShowMenuBar, "por defecto el menú de la barra debe verse (D-2)");
            Check(d.HiddenTabs != null && d.HiddenTabs.Count == 0, "por defecto no hay pestañas ocultas");
            Check(d.HiddenPanels != null && d.HiddenPanels.Count == 0, "por defecto no hay paneles ocultos");

            // RF-7: ida y vuelta por XML
            var o = new MenuOptions { ShowRibbon = true, ShowMenuBar = false };
            o.HiddenTabs.Add("ITCP_TAB_VOL");
            o.HiddenPanels.Add("Mallas");
            o.HiddenPanels.Add("Presentación");
            var back = RoundTrip(new MenuConfigProbe { Other = 7, Menu = o }).Menu;
            Check(back.ShowRibbon && !back.ShowMenuBar, "ida y vuelta: cinta y barra");
            Check(back.HiddenTabs.SequenceEqual(new[] { "ITCP_TAB_VOL" }), "ida y vuelta: pestañas ocultas «" + string.Join(", ", back.HiddenTabs) + "»");
            Check(back.HiddenPanels.SequenceEqual(new[] { "Mallas", "Presentación" }), "ida y vuelta: paneles ocultos «" + string.Join(", ", back.HiddenPanels) + "»");

            // RF-7, casos límite: config.xml de una versión anterior, sin la sección, o con la sección a medias
            var old = FromXml("<MenuConfigProbe><Other>3</Other></MenuConfigProbe>").Menu;
            Check(old != null && old.ShowRibbon && old.ShowMenuBar && old.HiddenTabs.Count == 0 && old.HiddenPanels.Count == 0,
                "config.xml sin la sección: deben quedar los valores por defecto");
            var half = FromXml("<MenuConfigProbe><Menu><ShowMenuBar>false</ShowMenuBar></Menu></MenuConfigProbe>").Menu;
            Check(half.ShowRibbon && !half.ShowMenuBar, "sección a medias: lo que falta toma el valor por defecto");

            // RF-1, RF-4: por defecto se ven las 6 pestañas con todos sus paneles (los mismos objetos de la tabla)
            var all = MenuLayout.VisibleTabs(new MenuOptions(), tabs);
            Check(all.Count == tabs.Count, "por defecto se ven " + all.Count + " pestañas (esperadas " + tabs.Count + ")");
            for (int i = 0; i < Math.Min(all.Count, tabs.Count); i++)
            {
                Check(all[i].Id == tabs[i].Id && all[i].Title == tabs[i].Title, "pestaña visible " + i + ": " + all[i].Id);
                Check(all[i].Panels.SequenceEqual(tabs[i].Panels), "paneles de " + all[i].Id + " por defecto");
            }

            // Ocultar una pestaña
            var hTab = new MenuOptions(); hTab.HiddenTabs.Add("ITCP_TAB_VOL");
            var v1 = MenuLayout.VisibleTabs(hTab, tabs);
            Check(v1.Count == tabs.Count - 1 && v1.All(t => t.Id != "ITCP_TAB_VOL"), "ocultar ITCP_TAB_VOL");
            Check(v1.Select(t => t.Id).SequenceEqual(tabs.Where(t => t.Id != "ITCP_TAB_VOL").Select(t => t.Id)), "las demás pestañas mantienen su orden");

            // Ocultar un panel: su pestaña sigue, sin él y con el resto en orden
            var hPanel = new MenuOptions(); hPanel.HiddenPanels.Add("mallas");   // sin distinguir mayúsculas
            var sup = MenuLayout.VisibleTabs(hPanel, tabs).FirstOrDefault(t => t.Id == "ITCP_TAB_SUP");
            Check(sup != null, "ocultar el panel Mallas no quita su pestaña");
            if (sup != null)
                Check(sup.Panels.Select(p => p.Title).SequenceEqual(tabs.First(t => t.Id == "ITCP_TAB_SUP").Panels.Select(p => p.Title).Where(x => x != "Mallas")),
                    "pestaña Superficies sin Mallas: " + string.Join(", ", sup.Panels.Select(p => p.Title)));

            // Una pestaña con todos sus paneles ocultos no se muestra
            var hAll = new MenuOptions(); hAll.HiddenPanels.AddRange(new[] { "Hojas", "Utilidades", "Presentación" });
            Check(MenuLayout.VisibleTabs(hAll, tabs).All(t => t.Id != "ITCP_TAB_HOJAS"), "pestaña sin paneles visibles: no debe mostrarse");

            // Nombres que no existen (config.xml de otra versión): se ignoran
            var unk = new MenuOptions(); unk.HiddenTabs.Add("ITCP_TAB_NOEXISTE"); unk.HiddenPanels.Add("Panel que no existe");
            Check(MenuLayout.VisibleTabs(unk, tabs).Count == tabs.Count, "pestañas o paneles desconocidos deben ignorarse");

            // Cinta oculta: ninguna pestaña
            Check(MenuLayout.VisibleTabs(new MenuOptions { ShowRibbon = false, ShowMenuBar = true }, tabs).Count == 0, "con la cinta oculta no hay pestañas");

            // RF-8: no se puede ocultar todo
            Check(MenuLayout.CanAccept(new MenuOptions(), tabs), "por defecto se puede aceptar");
            Check(MenuLayout.CanAccept(new MenuOptions { ShowRibbon = false, ShowMenuBar = true }, tabs), "solo la barra: se puede aceptar");
            Check(MenuLayout.CanAccept(new MenuOptions { ShowRibbon = true, ShowMenuBar = false }, tabs), "solo la cinta: se puede aceptar");
            Check(!MenuLayout.CanAccept(new MenuOptions { ShowRibbon = false, ShowMenuBar = false }, tabs), "sin cinta ni barra: no se puede aceptar (RF-8)");
            var noTabs = new MenuOptions { ShowRibbon = true, ShowMenuBar = false };
            noTabs.HiddenTabs.AddRange(tabs.Select(t => t.Id));
            Check(!MenuLayout.CanAccept(noTabs, tabs), "cinta sin ninguna pestaña visible y sin barra: no se puede aceptar (RF-8)");
            noTabs.ShowMenuBar = true;
            Check(MenuLayout.CanAccept(noTabs, tabs), "cinta sin pestañas pero con barra: se puede aceptar");
        }

        /// <summary>
        /// Spec 065, RF-5 (T4.3): si se ha elegido el menú de la barra y el CAD tiene la barra de menús oculta (<c>MENUBAR</c> = 0),
        /// se avisa una vez explicando cómo mostrarla; en cualquier otro caso, nada. El aviso no cambia <c>MENUBAR</c>.
        /// </summary>
        static void TestMenuBarWarning()
        {
            string w = MenuLayout.MenuBarWarning(new MenuOptions(), 0);
            Check(!string.IsNullOrEmpty(w), "barra elegida y MENUBAR = 0: debe avisar");
            if (!string.IsNullOrEmpty(w))
            {
                Check(w.Contains("MENUBAR"), "el aviso debe nombrar MENUBAR: " + w);
                Check(w.Contains("1"), "el aviso debe decir cómo mostrarla (MENUBAR = 1): " + w);
                Check(w.StartsWith("IM-Terra:", StringComparison.Ordinal), "el aviso empieza por «IM-Terra:» como los demás: " + w);
            }
            Check(MenuLayout.MenuBarWarning(new MenuOptions(), 1) == null, "con la barra visible no hay aviso");
            Check(MenuLayout.MenuBarWarning(new MenuOptions { ShowMenuBar = false }, 0) == null, "sin el menú de la barra elegido no hay aviso");
            Check(MenuLayout.MenuBarWarning(null, 0) != null, "sin configuración (por defecto, barra elegida) y MENUBAR = 0: debe avisar");
        }

        static MenuConfigProbe RoundTrip(MenuConfigProbe c)
        {
            var ser = new XmlSerializer(typeof(MenuConfigProbe));
            using (var ms = new MemoryStream())
            {
                ser.Serialize(ms, c);
                ms.Position = 0;
                return (MenuConfigProbe)ser.Deserialize(ms);
            }
        }

        static MenuConfigProbe FromXml(string xml)
        {
            using (var sr = new StringReader(xml))
                return (MenuConfigProbe)new XmlSerializer(typeof(MenuConfigProbe)).Deserialize(sr);
        }
    }
}
