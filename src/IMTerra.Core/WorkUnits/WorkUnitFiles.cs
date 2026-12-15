using System;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Rutas de las bases de precios (BC3) y de ACV (spec 032c, RNF-1): las configuradas o, si no, las de la instalación de referencia (<c>Config\es\BIM</c>); sin ellas, ninguna.</summary>
    public static class WorkUnitFiles
    {
        public const string DefaultPriceBase = "BPDGC_nov2016.bc3", AcvName = "acv.csv";

        /// <summary>Carpetas donde buscar la instalación de referencia por defecto, de la versión más nueva a la más antigua.</summary>
        public static readonly string[] DefaultFolders =
        {
            RefProgram.InstallX86 + @"\Config\es\BIM",
            RefProgram.Install + @"\Config\es\BIM"
        };

        /// <summary>Carpeta de la instalación de referencia con las bases (la primera que existe); null si no hay ninguna.</summary>
        public static string RefFolder()
        {
            return DefaultFolders.FirstOrDefault(Directory.Exists);
        }

        /// <summary>Fichero BC3 que se usa: el configurado si existe; si no, la base por defecto de la instalación de referencia o el primer .bc3 de su carpeta; null si no hay.</summary>
        public static string ResolvePriceBase(string configured)
        {
            if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured.Trim())) return Path.GetFullPath(configured.Trim());
            string dir = RefFolder();
            if (dir == null) return null;
            string def = Path.Combine(dir, DefaultPriceBase);
            if (File.Exists(def)) return def;
            return Directory.GetFiles(dir, "*.bc3").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        }

        /// <summary>Fichero de ACV que se usa: el configurado si existe; si no, el de la instalación de referencia; null si no hay.</summary>
        public static string ResolveAcv(string configured)
        {
            if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured.Trim())) return Path.GetFullPath(configured.Trim());
            string dir = RefFolder();
            if (dir == null) return null;
            string f = Path.Combine(dir, AcvName);
            return File.Exists(f) ? f : null;
        }

        /// <summary>Lee la base de precios resuelta (null si no hay ninguna).</summary>
        public static PriceBase LoadPriceBase(string configured)
        {
            string p = ResolvePriceBase(configured);
            return p == null ? null : Bc3File.Read(p);
        }

        /// <summary>Lee la base de ACV resuelta (null si no hay ninguna).</summary>
        public static AcvBase LoadAcv(string configured)
        {
            string p = ResolveAcv(configured);
            return p == null ? null : AcvFile.Read(p);
        }
    }
}
