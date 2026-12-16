using System;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.MenuCommands))]

namespace IMTerra.Commands
{
    /// <summary>Órdenes del menú de la barra (spec 045): el aviso de las entradas sin función y el resumen de lo que falta.</summary>
    public class MenuCommands
    {
        /// <summary>El aviso de una entrada pendiente o que no aplica.</summary>
        internal static string Explain(string id)
        {
            return BarMenu.Explain(BarMenu.Find(BarMenu.Tree(CommandTable.Panels), id));
        }

        [CommandMethod("ITCP", "ITNODISPONIBLE", CommandFlags.Modal)]
        public void UnavailableCmd()
        {
            try
            {
                var o = new PromptStringOptions("\nEntrada del menú: ") { AllowSpaces = false };
                var r = CadUtil.Ed.GetString(o);
                if (r.Status != PromptStatus.OK) return;
                CadUtil.Msg(Explain(r.StringResult));
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Resumen por submenú y, en un fichero, la lista de lo que falta. Devuelve el texto de la línea de comandos.</summary>
        internal static string Pending(string folder)
        {
            var refData = BarMenu.RefTree();
            string path = Path.Combine(folder, "IMTerra_menu_pendiente.txt");
            File.WriteAllText(path, BarMenu.Report(refData, true), new UTF8Encoding(true));
            return BarMenu.Report(refData, false) + "Lista de lo que falta, submenú a submenú: " + path;
        }

        [CommandMethod("ITCP", "ITMENUPENDIENTE", CommandFlags.Modal)]
        public void PendingCmd()
        {
            try { CadUtil.Msg(Pending(Path.GetTempPath())); }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>
        /// <c>ITMENU</c> (spec 065, T5.2): cuadro con la cinta, el menú de la barra, las pestañas y los paneles, con vista previa.
        /// Aceptar guarda (RF-7), pone <c>MENUBAR</c> = 1 solo si el usuario lo marcó (RF-5) y aplica en la sesión (RF-6).
        /// </summary>
        [CommandMethod("ITCP", "ITMENU", CommandFlags.Modal)]
        public void MenuDialog()
        {
            try
            {
                var settings = UI.AppSettings.Current;
                int menubar = 1;
                try { menubar = Convert.ToInt32(AcApp.GetSystemVariable("MENUBAR")); } catch { }
                using (var f = new UI.MenuForm(settings.Menu, CommandTable.Tabs, menubar))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != System.Windows.Forms.DialogResult.OK) return;
                    settings.Menu = f.Result;
                    UI.AppSettings.Save();
                    if (f.ShowMenuBarVariable)
                        try { AcApp.SetSystemVariable("MENUBAR", 1); }
                        catch (System.Exception ex) { CadUtil.Msg("IM-Terra: no se pudo mostrar la barra de menús: " + ex.Message); }
                    ApplyNow();
                    CadUtil.Msg(MenuEdit.Describe(settings.Menu, CommandTable.Tabs));
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>
        /// <c>-ITMENU</c> (spec 065, T5.1, T7.3): cinta, barra de menús, pestañas, paneles y su orden por línea de órdenes, para guiones y pruebas.
        /// El diálogo está en el núcleo (<see cref="MenuEdit.CommandLine"/>); si hubo cambios se guardan (RF-7) y se aplican
        /// en la sesión abierta (RF-6). Nunca deja IM-Terra sin cinta y sin barra (RF-8).
        /// </summary>
        [CommandMethod("ITCP", "-ITMENU", CommandFlags.Modal)]
        public void MenuCommandLine()
        {
            try
            {
                var settings = UI.AppSettings.Current;
                bool changed = MenuEdit.CommandLine(settings.Menu, CommandTable.Tabs,
                    Ask,
                    msg => Prompts.String(msg, ""),
                    CadUtil.Msg,
                    BarMenu.TopTitles(BarMenu.Tree(CommandTable.Panels)));
                if (!changed) return;
                UI.AppSettings.Save();
                ApplyNow();
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>
        /// Pregunta con palabras clave sin que el CAD repita las opciones: el mensaje ya las trae entre corchetes
        /// (<c>Prompts.Keyword</c> deja que AutoCAD las añada otra vez).
        /// </summary>
        static string Ask(string msg, string[] keys, string def)
        {
            var o = new PromptKeywordOptions("\n" + msg) { AllowNone = true, AppendKeywordsToMessage = false };
            foreach (var k in keys) o.Keywords.Add(k);
            if (def != null) o.Keywords.Default = def;
            var r = CadUtil.Ed.GetKeywords(o);
            if (r.Status == PromptStatus.None) return def;
            return r.Status == PromptStatus.OK ? (string.IsNullOrEmpty(r.StringResult) ? def : r.StringResult) : null;
        }

        /// <summary>RF-6: pone la cinta y el menú de la barra como dice la configuración, sin reiniciar. En <c>accoreconsole</c> no hay ninguno de los dos.</summary>
        internal static void ApplyNow()
        {
            if (Plugin.IsCoreConsole) return;
            try { BuildRibbon(); }
            catch (System.Exception ex) { CadUtil.Msg("IM-Terra: no se pudo rehacer la cinta: " + ex.Message); }
            try { EnsureMenu(); }
            catch (System.Exception ex) { CadUtil.Msg("IM-Terra: no se pudo poner el menú de la barra: " + (ex.InnerException?.Message ?? ex.Message)); }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void BuildRibbon() => UI.RibbonBuilder.Build();

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void EnsureMenu() => UI.MenuHost.Ensure();
    }
}
