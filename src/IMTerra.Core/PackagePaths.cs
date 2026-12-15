using System;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>
    /// Rutas dentro del paquete instalado (<c>IMTerra.bundle</c>) a partir de la carpeta de la DLL cargada (spec 013, RF-4 y RF-6).
    /// La DLL de AutoCAD 2018-2024 está en <c>Contents</c>; las de 2025-2026 y 2027, en <c>Contents\2025</c> y <c>Contents\2027</c>.
    /// Lo común (<c>actualizacion.json</c>, <c>Resources</c>) está una sola vez en <c>Contents</c>.
    /// </summary>
    public static class PackagePaths
    {
        static string Parent(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return null;
            try { return Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)); }
            catch { return null; }
        }

        static bool IsBundle(string dir) => dir != null && Path.GetFileName(dir).EndsWith(".bundle", StringComparison.OrdinalIgnoreCase);

        /// <summary>Carpeta <c>Contents</c> del paquete que contiene <paramref name="dllDir"/>, o null si la DLL no está en un paquete.</summary>
        static string ContentsOf(string dllDir)
        {
            string p = Parent(dllDir);
            if (IsBundle(p)) return dllDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (p != null && string.Equals(Path.GetFileName(p), "Contents", StringComparison.OrdinalIgnoreCase) && IsBundle(Parent(p))) return p;
            return null;
        }

        /// <summary>Carpeta <c>.bundle</c> desde la que se ha cargado la DLL de <paramref name="dllDir"/>, o null (compilación de desarrollo).</summary>
        public static string FindBundle(string dllDir) => Parent(ContentsOf(dllDir));

        /// <summary>
        /// Fichero <paramref name="relative"/> junto a la DLL o, si la DLL está en una subcarpeta de <c>Contents</c>, en <c>Contents</c>.
        /// No sale del paquete: fuera de un paquete sólo mira la carpeta de la DLL. Null si no está.
        /// </summary>
        public static string FindUp(string dllDir, string relative)
        {
            if (string.IsNullOrEmpty(dllDir)) return null;
            try
            {
                string own = Path.Combine(dllDir, relative);
                if (File.Exists(own)) return own;
                string contents = ContentsOf(dllDir);
                if (contents == null || string.Equals(contents, dllDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)) return null;
                string common = Path.Combine(contents, relative);
                return File.Exists(common) ? common : null;
            }
            catch { return null; }
        }
    }
}
