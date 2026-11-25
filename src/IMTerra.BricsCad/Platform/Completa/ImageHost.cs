using System;
using Autodesk.AutoCAD.DatabaseServices;

namespace IMTerra.Cad
{
    /// <summary>
    /// Versión de BricsCAD (spec 015). Medido en BricsCAD V25 Pro: <c>RasterImageDef.Load()</c> sobre una definición que todavía
    /// no está en la base de datos provoca una violación de acceso nativa (<c>OdDbRasterImageDef::load</c> →
    /// <c>setActiveFileName</c>), que cierra el comando sin mensaje ni excepción .NET. Por eso aquí primero se guarda la
    /// definición en el diccionario y después se carga.
    /// </summary>
    internal static class ImageHost
    {
        public static RasterImageDef CreateDef(Transaction tr, DBDictionary dict, string path)
        {
            var def = new RasterImageDef { SourceFileName = path };
            string key = RasterImageDef.SuggestName(dict, path);
            dict.SetAt(key, def);
            tr.AddNewlyCreatedDBObject(def, true);
            def.Load();
            return def;
        }

        /// <summary>
        /// Medido en BricsCAD V25 Pro: una de estas dos llamadas (<c>RasterImage.EnableReactors</c>, <c>AssociateRasterDef</c>) lanza
        /// NotImplementedException. La imagen se inserta igual y apunta a su definición por <c>ImageDefId</c>; solo se pierde el aviso
        /// de uso a la definición.
        /// </summary>
        public static void Associate(RasterImage img, RasterImageDef def)
        {
            try { RasterImage.EnableReactors(true); } catch (NotImplementedException) { }
            try { img.AssociateRasterDef(def); } catch (NotImplementedException) { }
        }
    }
}
