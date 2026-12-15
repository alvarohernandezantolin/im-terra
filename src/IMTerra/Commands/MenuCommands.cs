using System;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;

[assembly: CommandClass(typeof(IMTerra.Commands.MenuCommands))]

namespace IMTerra.Commands
{
    /// <summary>Órdenes del menú de la barra como el de REF25 (spec 045): el aviso de las entradas sin función y el resumen de lo que falta.</summary>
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
    }
}
