using System;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>
    /// Dónde están el catálogo de firmes y la librería de materiales de MDT (spec 032b1, RF-3, decisión D-7): una carpeta configurable (<c>Config\es\Secciones</c>);
    /// si no se indica o no sirve, la de la instalación de MDT si existe. Los ficheros solo se leen, nunca se copian al repositorio.
    /// </summary>
    public static class PavementFiles
    {
        public const string CatalogName = "firmes.cat", MaterialsName = "mdt.mtr";

        /// <summary>Carpetas donde buscar MDT por defecto, de la versión más nueva a la más antigua.</summary>
        public static readonly string[] DefaultFolders =
        {
            @"C:\Program Files (x86)\Aplitop\MDT25\Config\es\Secciones",
            @"C:\Program Files\Aplitop\MDT25\Config\es\Secciones"
        };

        /// <summary>
        /// Carpeta con <c>firmes.cat</c> (y, si está, <c>mdt.mtr</c>): la configurada si tiene el catálogo, si no la primera de <see cref="DefaultFolders"/> que lo tenga;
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
