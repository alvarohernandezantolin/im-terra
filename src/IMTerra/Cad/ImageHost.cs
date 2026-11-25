using Autodesk.AutoCAD.DatabaseServices;

namespace IMTerra.Cad
{
    /// <summary>
    /// Lo que cambia de un CAD a otro al crear la definición de una imagen raster (spec 015). Esta versión es la de AutoCAD:
    /// se carga la imagen y después se guarda la definición en el diccionario. BricsCAD la sustituye en
    /// <c>Platform/Completa</c> (ver <c>deploy/hosts/generar-fuentes.ps1</c>).
    /// </summary>
    internal static class ImageHost
    {
        /// <summary>Crea la definición de <paramref name="path"/>, la carga y la deja en <paramref name="dict"/> (abierto para escribir).</summary>
        public static RasterImageDef CreateDef(Transaction tr, DBDictionary dict, string path)
        {
            var def = new RasterImageDef { SourceFileName = path };
            def.Load();
            string key = RasterImageDef.SuggestName(dict, path);
            dict.SetAt(key, def);
            tr.AddNewlyCreatedDBObject(def, true);
            return def;
        }

        /// <summary>Enlaza la imagen con su definición (para que la definición cuente sus usos).</summary>
        public static void Associate(RasterImage img, RasterImageDef def)
        {
            RasterImage.EnableReactors(true);
            img.AssociateRasterDef(def);
        }
    }
}
