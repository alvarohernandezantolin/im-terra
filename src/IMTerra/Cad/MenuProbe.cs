using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;

[assembly: CommandClass(typeof(IMTerra.Cad.MenuProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del menú de la barra (spec 045, <c>ITPRUEBAMENUBARRA</c>): comprueba que <b>toda orden que lanza el menú existe en esta DLL</b> (atributos
    /// <c>CommandMethod</c>), que las de la cinta también, que el <c>.cui</c> escrito es el de esta versión y que los avisos de las entradas sin función salen.
    /// El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>menu_probe.txt</c>).
    /// </summary>
    public class MenuProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        [CommandMethod("ITCP", "ITPRUEBAMENUBARRA", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                var registered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var type in typeof(MenuProbe).Assembly.GetTypes())
                    foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                        foreach (CommandMethodAttribute a in m.GetCustomAttributes(typeof(CommandMethodAttribute), false))
                            registered.Add(a.GlobalName);
                sb.AppendLine("Órdenes registradas en la DLL: " + registered.Count);

                var tree = BarMenu.Tree(CommandTable.Panels);
                var menu = tree.All().Where(n => n.Kind == MenuKind.Command || n.Kind == MenuKind.Partial).Select(n => n.Cmd).Distinct().ToList();
                var lost = menu.Where(c => !registered.Contains(c)).ToList();
                Check(sb, ref bad, "Toda orden que lanza el menú existe en esta DLL", lost.Count == 0, lost.Count == 0 ? menu.Count + " órdenes distintas" : "faltan: " + string.Join(", ", lost));
                var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).Where(c => !registered.Contains(c)).ToList();
                Check(sb, ref bad, "Toda orden de la cinta existe en esta DLL", ribbon.Count == 0, string.Join(", ", ribbon));
                Check(sb, ref bad, "La orden de aviso existe", registered.Contains(BarMenu.UnavailableCommand), "");

                // El .cui solo lo escribe y lo carga la versión de BricsCAD (Platform\Completa\MenuHost.cs); en AutoCAD CuiPath es null
                string cui = UI.MenuHost.CuiPath;
                if (cui == null) sb.AppendLine("OMITIDO El .cui del menú solo existe en BricsCAD.");
                else
                {
                    string expected = MenuCui.Build(CommandTable.Panels);
                    bool same = File.Exists(cui) && File.ReadAllText(cui, Encoding.UTF8) == expected;
                    Check(sb, ref bad, "El .cui que carga BricsCAD es el de esta versión", same, cui);
                }
                if (cui != null && File.Exists(cui))
                {
                    var macros = XDocument.Load(cui).Descendants("MenuMacro").Select(x => (string)x.Element("Macro").Element("Command")).ToList();
                    var names = macros.Where(c => !c.StartsWith("^C^C_.", StringComparison.Ordinal)).Select(c => c.Substring(5).Split(' ')[0]).Where(c => !registered.Contains(c)).Distinct().ToList();
                    Check(sb, ref bad, "Ninguna macro del fichero lanza una orden desconocida", names.Count == 0, macros.Count + " macros" + (names.Count > 0 ? ": " + string.Join(", ", names) : ""));
                }

                // Spec 065, T6.1 (RF-3): con interfaz, el menú «IM-Terra» que hay en AutoCAD coincide con el árbol entrada a entrada.
                // Solo AutoCAD lo crea por COM (MenuHost.Differences); se busca por reflexión para no exigirlo a BricsCAD.
                var differences = typeof(UI.MenuHost).GetMethod("Differences", BindingFlags.NonPublic | BindingFlags.Static);
                if (Plugin.IsCoreConsole || differences == null) sb.AppendLine("OMITIDO El menú de la barra por COM solo se comprueba en AutoCAD con interfaz.");
                else if (!UI.AppSettings.Current.Menu.ShowMenuBar) sb.AppendLine("OMITIDO El menú de la barra está desactivado en ITMENU.");
                else
                {
                    var d = (List<string>)differences.Invoke(null, null);
                    Check(sb, ref bad, "El menú «IM-Terra» de AutoCAD coincide con el árbol", d != null && d.Count == 0,
                          d == null ? "el menú no está creado" : d.Count == 0 ? tree.All().Count() + " entradas" : string.Join("; ", d));
                    var onBar = typeof(UI.MenuHost).GetMethod("OnMenuBar", BindingFlags.NonPublic | BindingFlags.Static);
                    Check(sb, ref bad, "El menú está en la barra", onBar != null && (bool)onBar.Invoke(null, null), "");

                    // T7.4 (RF-6, RF-15): con otro orden de submenús el menú se rehace igual al previsto, y al volver al de antes también.
                    // Solo en memoria: config.xml no se toca.
                    var ensure = typeof(UI.MenuHost).GetMethod("Ensure", BindingFlags.NonPublic | BindingFlags.Static);
                    var opts = UI.AppSettings.Current.Menu;
                    var saved = new List<string>(opts.BarOrder ?? new List<string>());
                    try
                    {
                        var titles = BarMenu.TopTitles(BarMenu.Tree(CommandTable.Panels));
                        opts.BarOrder = MenuEdit.BarTitles(opts, titles).AsEnumerable().Reverse().ToList();
                        ensure.Invoke(null, null);
                        var d2 = (List<string>)differences.Invoke(null, null);
                        Check(sb, ref bad, "T7.4: con los submenús al revés, el menú coincide con el previsto", d2 != null && d2.Count == 0,
                              d2 == null ? "el menú no está" : string.Join("; ", d2));
                    }
                    finally
                    {
                        opts.BarOrder = saved;
                        ensure.Invoke(null, null);
                    }
                    var d3 = (List<string>)differences.Invoke(null, null);
                    Check(sb, ref bad, "T7.4: de vuelta al orden guardado, el menú coincide", d3 != null && d3.Count == 0, d3 == null ? "el menú no está" : string.Join("; ", d3));
                }

                var pending = tree.All().Where(n => n.Kind == MenuKind.Pending || n.Kind == MenuKind.NotApplicable).ToList();
                Check(sb, ref bad, "Cada entrada sin función tiene su aviso", pending.All(n => MenuCommands.Explain(n.Id).Contains("«" + n.Text + "»")), pending.Count + " avisos");
                var sample = pending.FirstOrDefault(n => n.Kind == MenuKind.Pending);
                if (sample != null) sb.AppendLine("Ejemplo: " + MenuCommands.Explain(sample.Id));
                string report = MenuCommands.Pending(outDir);
                Check(sb, ref bad, "Resumen y lista de pendientes", report.Contains("TOTAL:") && File.Exists(Path.Combine(outDir, "IMTerra_menu_pendiente.txt")), "");
                sb.AppendLine(report);
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("FALLO excepción: " + ex);
                bad++;
            }
            finally
            {
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "menu_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }

        /// <summary>Huella de la vista previa del cuadro de ITMENU (sus píxeles).</summary>
        static string Hash(UI.MenuForm f)
        {
            using (var bmp = f.RenderPreview())
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                using (var sha = System.Security.Cryptography.SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(ms.ToArray()));
            }
        }

        /// <summary>
        /// Sonda de <c>-ITMENU</c> (spec 065, T5.1; RF-4, RF-6, RF-7, RF-8), sin interfaz: la orden existe; el mismo diálogo de
        /// <c>-ITMENU</c>, con respuestas escritas, cambia una <b>copia</b> de la configuración (no se toca el <c>config.xml</c> del
        /// usuario, y se comprueba al final); lo que se pediría construir; ida y vuelta por XML con <c>AppSettings</c> entero; y que
        /// aplicar en la sesión no falla. La cinta y la barra no existen en <c>accoreconsole</c>: lo visible se valida a mano.
        /// Informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>menu065_probe.txt</c>).
        /// </summary>
        [CommandMethod("ITCP", "ITPRUEBAMENU065", CommandFlags.Modal)]
        public void RunMenu065()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            var sb = new StringBuilder();
            int bad = 0;
            string file = UI.AppSettings.FilePath;
            byte[] before = File.Exists(file) ? File.ReadAllBytes(file) : null;
            string mineBefore = MenuEdit.Describe(UI.AppSettings.Current.Menu, CommandTable.Tabs);
            try
            {
                var registered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var type in typeof(MenuProbe).Assembly.GetTypes())
                    foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                        foreach (CommandMethodAttribute a in m.GetCustomAttributes(typeof(CommandMethodAttribute), false))
                            registered.Add(a.GlobalName);
                Check(sb, ref bad, "La orden -ITMENU existe", registered.Contains("-ITMENU"), "");

                var tabs = CommandTable.Tabs;
                Check(sb, ref bad, "Sin configuración: cinta y barra (D-2)", new UI.AppSettings().Menu.ShowRibbon && new UI.AppSettings().Menu.ShowMenuBar, "");

                // El diálogo de -ITMENU sobre una copia: ocultar «IM-Terra Hojas» y «Mallas», la cinta, intentar quitar también la barra
                var copy = UI.AppSettings.Clone(UI.AppSettings.Current);
                MenuEdit.Reset(copy.Menu);
                var said = new List<string>();
                var answers = new Queue<string>(new[] { "Pestana", "No", "Panel", "No", "Cinta", "No", "Barra", "No", "Cinta", "Si", "Salir" });
                var names = new Queue<string>(new[] { "Hojas", "Mallas" });
                bool changed = MenuEdit.CommandLine(copy.Menu, tabs,
                    (msg, keys, def) => answers.Count > 0 ? answers.Dequeue() : null,
                    msg => names.Count > 0 ? names.Dequeue() : null,
                    said.Add);
                Check(sb, ref bad, "-ITMENU cambia la configuración", changed, "");
                Check(sb, ref bad, "RF-8: no deja ocultar la cinta y la barra a la vez", said.Contains(MenuEdit.NothingVisible), "");
                var plan = MenuLayout.VisibleTabs(copy.Menu, tabs);
                string got = string.Join("|", plan.Select(t => t.Id + ":" + string.Join(",", t.Panels.Select(p => p.Title))));
                bool tabsOk = plan.Count == tabs.Count - 1 && plan.All(t => t.Id != "ITCP_TAB_HOJAS")
                              && plan.First(t => t.Id == "ITCP_TAB_SUP").Panels.All(p => p.Title != "Mallas")
                              && plan.Sum(t => t.Panels.Count) == tabs.Where(t => t.Id != "ITCP_TAB_HOJAS").Sum(t => t.Panels.Count) - 1;
                Check(sb, ref bad, "RF-4: se pediría construir 6 pestañas, sin «Mallas»", tabsOk, got);
                Check(sb, ref bad, "Cinta y barra a la vista al terminar", copy.Menu.ShowRibbon && copy.Menu.ShowMenuBar, "");

                // RF-7: ida y vuelta por XML con AppSettings entero
                var back = UI.AppSettings.Clone(copy);
                Check(sb, ref bad, "RF-7: la elección se guarda y se lee igual",
                      MenuEdit.Describe(back.Menu, tabs) == MenuEdit.Describe(copy.Menu, tabs), MenuEdit.Describe(back.Menu, tabs).Replace("\r\n", " / "));

                // T7.3 (RF-18): -ITMENU, opción Orden, sobre la misma copia: Hojas la primera, Mallas a IM-Terra, Superficies la primera de la barra
                var barTitles = BarMenu.TopTitles(BarMenu.Tree(CommandTable.Panels));
                var oAnswers = new Queue<string>(new[] { "Orden", "Pestana", "Orden", "Panel", "Orden", "Barra", "Salir" });
                var oTexts = new Queue<string>(new[] { "Hojas", "1", "Mallas", "IM-Terra", "", "Superficies", "1" });
                said.Clear();
                bool oChanged = MenuEdit.CommandLine(copy.Menu, tabs,
                    (msg, keys, def) => oAnswers.Count > 0 ? oAnswers.Dequeue() : null,
                    msg => oTexts.Count > 0 ? oTexts.Dequeue() : null, said.Add, barTitles);
                var arranged = MenuLayout.Arrange(copy.Menu, tabs);
                Check(sb, ref bad, "RF-18: -ITMENU Orden pone Hojas la primera, Mallas al final de IM-Terra y Superficies la primera de la barra",
                      oChanged && arranged[0].Id == "ITCP_TAB_HOJAS" && arranged.First(t => t.Id == "ITCP_TAB").Panels.Last().Title == "Mallas"
                      && copy.Menu.BarOrder.Count == barTitles.Count && copy.Menu.BarOrder[0] == "Superficies",
                      string.Join(",", arranged.Select(t => t.Id)));
                var plan2 = MenuLayout.VisibleTabs(copy.Menu, tabs);
                Check(sb, ref bad, "Con el orden, sigue oculto lo que se ocultó (Hojas y Mallas)",
                      plan2.All(t => t.Id != "ITCP_TAB_HOJAS") && plan2.SelectMany(t => t.Panels).All(p => p.Title != "Mallas"), "");
                Check(sb, ref bad, "El menú de la barra sigue el orden", BarMenu.TopTitles(BarMenu.Arrange(BarMenu.Tree(CommandTable.Panels), copy.Menu.BarOrder))[0] == "Superficies", "");
                var back2 = UI.AppSettings.Clone(copy);
                Check(sb, ref bad, "RF-17: el orden se guarda y se lee igual",
                      MenuEdit.Describe(back2.Menu, tabs) == MenuEdit.Describe(copy.Menu, tabs) && back2.Menu.BarOrder.SequenceEqual(copy.Menu.BarOrder),
                      MenuEdit.Describe(back2.Menu, tabs).Replace("\r\n", " / "));

                // T5.2: el cuadro de ITMENU. La vista previa cambia con cada clase de casilla; Aceptar no deja ocultarlo todo
                Check(sb, ref bad, "La orden ITMENU existe", registered.Contains("ITMENU"), "");
                // T5.3: ITAYUDA la lista y su botón de la cinta tiene icono en Font-GIS
                Check(sb, ref bad, "ITAYUDA lista ITMENU", GeneralCommands.Commands.Any(c => c[0] == "ITMENU" && c[1].Contains("-ITMENU")), "");
                var glyphs = UI.RibbonBuilder.MissingGlyphs();
                Check(sb, ref bad, "El botón de ITMENU tiene icono en Font-GIS", glyphs != null && !glyphs.Contains("ITMENU"), glyphs == null ? "sin fuente" : glyphs.Count + " sin icono");
                // Escala de pantalla: a 100 % y al 125 % (simulado) ningún control tapa a otro ni se sale de la ventana
                foreach (float k in new[] { 1f, 1.25f, 1.5f })
                {
                    UI.MenuForm.TestScale = k;
                    try
                    {
                        using (var f = new UI.MenuForm(new MenuOptions(), tabs, 0))
                        {
                            var probs = f.LayoutProblems();
                            Check(sb, ref bad, "Cuadro de ITMENU al " + (int)(k * 100) + " %: nada se monta ni se sale", probs.Count == 0, string.Join("; ", probs));
                        }
                    }
                    finally { UI.MenuForm.TestScale = 0; }
                }

                // T7.5 (RF-13 a RF-16): orden en el cuadro. Cada movimiento cambia la vista previa y Aceptar devuelve el orden
                using (var f = new UI.MenuForm(new MenuOptions(), tabs, 1))
                {
                    string h0 = Hash(f);
                    f.Select("ITCP_TAB_HOJAS"); f.Up();
                    string h1 = Hash(f);
                    Check(sb, ref bad, "T7.5: «Subir» una pestaña cambia el orden y la vista previa",
                          MenuLayout.Arrange(f.Current, tabs).Select(t => t.Id).ToList().IndexOf("ITCP_TAB_HOJAS") == tabs.Count - 2 && h1 != h0, "");
                    f.Select("Ayuda"); for (int k = 0; k < 10; k++) f.Up();
                    string h2 = Hash(f);
                    Check(sb, ref bad, "T7.5: «Subir» un panel lo lleva al principio de su pestaña, sin salir de ella",
                          MenuLayout.Arrange(f.Current, tabs).First(t => t.Id == "ITCP_TAB").Panels[0].Title == "Ayuda" && h2 != h1, "");
                    f.Select("Mallas"); f.MoveTo("ITCP_TAB");
                    var cur = MenuLayout.Arrange(f.Current, tabs);
                    Check(sb, ref bad, "T7.5: «Llevar a…» pone Mallas al final de IM-Terra",
                          cur.First(t => t.Id == "ITCP_TAB").Panels.Last().Title == "Mallas" && cur.First(t => t.Id == "ITCP_TAB_SUP").Panels.All(p => p.Title != "Mallas") && Hash(f) != h2, "");
                    f.Down();
                    Check(sb, ref bad, "T7.5: «Bajar» el último panel no lo saca de su pestaña",
                          MenuLayout.Arrange(f.Current, tabs).First(t => t.Id == "ITCP_TAB").Panels.Last().Title == "Mallas", "");
                    f.SetPanel("Mallas", false);
                    Check(sb, ref bad, "T7.5: la casilla de un panel movido lo oculta", f.Current.HiddenPanels.Contains("Mallas"), "");
                    f.SetPanel("Mallas", true);
                    string hRibbon = Hash(f);
                    f.SelectBar("Superficies");
                    string hBar = Hash(f);
                    Check(sb, ref bad, "T7.5: la página «Barra de menús» despliega el menú en la vista previa", hBar != hRibbon, "");
                    for (int k = 0; k < 30; k++) f.Up();
                    Check(sb, ref bad, "T7.5: «Subir» un submenú de la barra lo pone el primero",
                          f.Current.BarOrder.Count > 0 && f.Current.BarOrder[0] == "Superficies" && Hash(f) != hBar, string.Join(",", f.Current.BarOrder.Take(3)));
                    f.Accept();
                    var res = f.Result;
                    Check(sb, ref bad, "T7.5: Aceptar devuelve el orden de la cinta y de la barra",
                          res != null && MenuLayout.Arrange(res, tabs).Select(t => t.Id).SequenceEqual(cur.Select(t => t.Id)) && res.BarOrder[0] == "Superficies", "");
                }
                using (var f = new UI.MenuForm(new MenuOptions(), tabs, 1))
                {
                    f.Select("ITCP_TAB_HOJAS"); f.Up();
                    f.SelectBar("BIM"); f.Up();
                    f.ResetAll();
                    Check(sb, ref bad, "T7.5: «Restablecer» vuelve al orden de siempre (RF-16)", f.Current.Order.Count == 0 && f.Current.BarOrder.Count == 0, "");
                }

                using (var f = new UI.MenuForm(new MenuOptions(), tabs, 0))
                {
                    string last = Hash(f);
                    Action<string, Action> step = (name, act) =>
                    {
                        act();
                        string h = Hash(f);
                        Check(sb, ref bad, "La vista previa cambia: " + name, h != last, "");
                        last = h;
                    };
                    step("pestaña «IM-Terra Hojas» desmarcada", () => f.SetTab("ITCP_TAB_HOJAS", false));
                    step("panel «Mallas» desmarcado", () => f.SetPanel("Mallas", false));
                    step("menú de la barra desmarcado", () => f.SetMenuBar(false));
                    step("cinta desmarcada", () => f.SetRibbon(false));
                    Check(sb, ref bad, "RF-8: con cinta y barra desmarcadas no se puede aceptar", !MenuLayout.CanAccept(f.Current, tabs), "");
                    step("menú de la barra marcado otra vez", () => f.SetMenuBar(true));
                    var cur = f.Current;
                    Check(sb, ref bad, "El cuadro lleva lo elegido", !cur.ShowRibbon && cur.ShowMenuBar && cur.HiddenTabs.Contains("ITCP_TAB_HOJAS") && cur.HiddenPanels.Contains("Mallas"),
                          MenuEdit.Describe(cur, tabs).Replace("\r\n", " / "));
                    Check(sb, ref bad, "RF-5: con MENUBAR = 0 ofrece mostrar la barra, sin marcar", !f.ShowMenuBarVariable, "");
                    // Con el cuadro sin mostrar (como después de cerrarlo): marcada, se pide MENUBAR = 1
                    f.SetMenuBarVariable(true);
                    Check(sb, ref bad, "RF-5: marcada, se pide MENUBAR = 1 (también con el cuadro cerrado)", f.ShowMenuBarVariable, "");
                }
                using (var f = new UI.MenuForm(new MenuOptions(), tabs, 1))
                {
                    f.SetMenuBarVariable(true);
                    Check(sb, ref bad, "Con MENUBAR = 1 no se ofrece", !f.ShowMenuBarVariable, "");
                }

                // RF-6: aplicar en la sesión no falla (en accoreconsole no hace nada)
                MenuCommands.ApplyNow();
                Check(sb, ref bad, "RF-6: aplicar en la sesión no falla", true, Plugin.IsCoreConsole ? "accoreconsole: sin cinta ni barra" : "");
                sb.AppendLine(MenuEdit.Describe(copy.Menu, tabs));
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("FALLO excepción: " + ex);
                bad++;
            }
            finally
            {
                byte[] after = File.Exists(file) ? File.ReadAllBytes(file) : null;
                bool same = before == null ? after == null : after != null && before.SequenceEqual(after);
                Check(sb, ref bad, "El config.xml del usuario no cambia", same && MenuEdit.Describe(UI.AppSettings.Current.Menu, CommandTable.Tabs) == mineBefore, "");
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "menu065_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
