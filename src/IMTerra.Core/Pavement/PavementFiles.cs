using System;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>
    /// Dónde están el catálogo de firmes y la librería de materiales de REF (spec 032b1, RF-3, decisión D-7): una carpeta configurable (<c>Config\es\Secciones</c>);
    /// si no se indica o no sirve, la de la instalación de REF si existe. Los ficheros solo se leen, nunca se copian al repositorio.
    /// </summary>
    public static class PavementFiles
    {
        public const string CatalogName = "firmes.cat", MaterialsName = "REF.mtr";

        /// <summary>Carpetas donde buscar REF por defecto, de la versión más nueva a la más antigua.</summary>
        public static readonly string[] DefaultFolders =
        {
            @"C:\Program Files (x86)\el editor del programa de referencia\REF25\Config\es\Secciones",
            @"C:\Program Files\el editor del programa de referencia\REF25\Config\es\Secciones"
        };

        /// <summary>
        /// Carpeta con <c>firmes.cat</c> (y, si está, <c>REF.mtr</c>): la configurada si tiene el catálogo, si no la primera de <see cref="DefaultFolders"/> que lo tenga;
        /// null si no hay ninguna (las capas se definen a mano).
        /// </summary>
        public static string Resolve(string configured)
        {
            if (!string.IsNullOrWhiteSpace(configured))
            {
                string c = configured.Trim();
                if (File.Exists(Path.Combine(c, CatalogName))) return Path.GetFullPath(c);
            }
            foreach (string d in DefaultFolders) if (File.Exists(Path.Combine(d, CatalogName))) return d;
            return null;
        }

        public static string CatalogPath(string folder) { return Path.Combine(folder, CatalogName); }
        public static string MaterialsPath(string folder) { return Path.Combine(folder, MaterialsName); }
    }
}
