using System;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

// Arranque de la etapa mínima: sólo anuncia la carga; el comando ITDIAG (compartido) escribe el informe de diagnóstico.
// Está escrito con los nombres de AutoCAD y se transforma con el mapa de la plataforma, como el resto.
[assembly: ExtensionApplication(typeof(IMTerra.Platform.MinimalPlugin))]

namespace IMTerra.Platform
{
    public class MinimalPlugin : IExtensionApplication
    {
        public void Initialize()
        {
            string msg = "IM-Terra (etapa mínima) cargado. Escriba ITDIAG para generar el informe de diagnóstico.";
            try { AcApp.DocumentManager.MdiActiveDocument.Editor.WriteMessage("\n" + msg); }
            catch { Console.WriteLine(msg); }
        }

        public void Terminate() { }
    }
}
