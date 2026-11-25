using System;
using System.IO;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Commands
{
    /// <summary>
    /// «Editor de transversales» (spec 037b, RF-15 y RF-16): abre una ventana modal para recorrer los cortes de un <c>.TRA</c> por P.K., ver los vecinos y editar los
    /// vértices con la tabla o con el ratón. La lógica de edición está en <c>IMTerra.Core</c> (<c>ProfileEditModel</c>); no modifica el dibujo.
    /// </summary>
    public partial class CrossCommands
    {
        [CommandMethod("ITCP", "ITTRAREVISAR", CommandFlags.Modal)]
        public void ReviewCmd()
        {
            try
            {
                var o = Cfg.Review;
                if (!OptionsForm.Edit("Revisar transversales", ref o, "Abre el editor de transversales: recorra los cortes de un .TRA por P.K. (con los vecinos en colores), edite los vértices en la tabla o con el ratón y guarde con copia .BAK.")) return;
                Cfg.Review = o;
                string tra = Path.GetFullPath(RequireFile(o.TraFile, "fichero .TRA"));
                if (!File.Exists(tra)) throw new FileNotFoundException("No existe el fichero: " + tra, tra);
                AppSettings.Save();
                ProfileEditorForm.Run(tra);
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
