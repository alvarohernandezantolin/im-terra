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
    }
}
