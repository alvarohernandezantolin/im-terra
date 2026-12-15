using System;
using System.IO;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.GuitarCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Guitarras definibles (spec 035): el cuadro «Definición de Guitarras». El cálculo y la disposición están en <c>IMTerra.Core</c> (<c>Guitar</c>); aquí solo se
    /// abre la ventana y se guarda el <c>.ITGTR</c>. Ningún comando modifica el dibujo.
    /// </summary>
    public class GuitarCommands
    {
        [CommandMethod("ITCP", "ITGUITARRA", CommandFlags.Modal)]
        public void DefineCmd()
        {
            try
            {
                using (var f = new GuitarEditorForm(GuitarDefinition.Template(RefProgram.CodeLower)))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != System.Windows.Forms.DialogResult.OK) return;
                    var g = f.Result;
                    if (g.Elements.Count == 0) { CadUtil.Msg("La guitarra está vacía: no se guarda."); return; }
                    if (f.SavedPath == null) f.SaveFile();
                    if (f.SavedPath != null)
                        CadUtil.Msg("Guitarra «" + g.Name + "» guardada en " + f.SavedPath + ". Para usarla, escriba esa ruta en «Guitarra definida» de ITPERLON, de la rasante o de ITTRADIBUJAR.");
                    else CadUtil.Msg("La guitarra no se ha guardado: no se podrá usar.");
                }
            }
            catch (System.Exception ex)
            {
                if (ex is ArgumentException || ex is FormatException || ex is IOException) CadUtil.Msg("** " + ex.Message);
                else Prompts.Exception(ex);
            }
        }
    }
}
