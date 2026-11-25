using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Dónde están los dibujos <c>.dwg</c> de los bloques de la BDC (spec 010, RF-11): la carpeta de bloques del usuario y, si el programa de referencia está
    /// instalado, su carpeta <c>Bloques</c> (<c>Planta</c> de cada idioma). Sin referencias de CAD.
    /// </summary>
    public static class BlockLocator
    {
        /// <summary>
        /// Carpetas donde buscar, por orden de preferencia y solo las que existen: la del usuario; después, por cada carpeta <c>Config</c> de
        /// el programa de referencia, <c>Bloques\&lt;idioma&gt;\Planta</c> (o <c>Bloques\&lt;idioma&gt;</c> si no tiene <c>Planta</c>) de cada idioma y, al final, <c>Bloques</c>.
        /// </summary>
        public static List<string> Folders(string userFolder, IEnumerable<string> el programa de referenciaConfigRoots, IEnumerable<string> languages)
        {
            var res = new List<string>();
            Action<string> add = p =>
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                try { if (Directory.Exists(p) && !res.Contains(p, StringComparer.OrdinalIgnoreCase)) res.Add(p); } catch (Exception) { }
            };
            add(userFolder);
            var langs = (languages ?? new string[0]).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            foreach (string cfg in el programa de referenciaConfigRoots ?? new string[0])
            {
                if (string.IsNullOrWhiteSpace(cfg)) continue;
                string parent;
                try { parent = Path.GetDirectoryName(cfg.TrimEnd('\\', '/')); } catch (Exception) { continue; }
                if (string.IsNullOrEmpty(parent)) continue;
                string bloques = Path.Combine(parent, "Bloques");
                foreach (string lang in langs)
                {
                    string dir = Path.Combine(bloques, lang);
                    string planta = Path.Combine(dir, "Planta");
                    try { add(Directory.Exists(planta) ? planta : dir); } catch (Exception) { }
                }
                add(bloques);
            }
            return res;
        }

        /// <summary>
        /// Ruta del <c>&lt;nombre&gt;.dwg</c> en la primera carpeta (con sus subcarpetas) que lo tenga, sin distinguir mayúsculas; si hay varios en la
        /// misma carpeta, el primero por orden alfabético de ruta. Null si no está o si el nombre no puede ser un fichero.
        /// </summary>
        public static string FindDwg(string blockName, IEnumerable<string> folders)
        {
            if (string.IsNullOrWhiteSpace(blockName) || folders == null) return null;
            string name = blockName.Trim();
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            string file = name + ".dwg";
            foreach (string folder in folders)
            {
                if (string.IsNullOrWhiteSpace(folder)) continue;
                try
                {
                    if (!Directory.Exists(folder)) continue;
                    var hit = Directory.EnumerateFiles(folder, file, SearchOption.AllDirectories)
                        .Where(f => string.Equals(Path.GetFileName(f), file, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                        .FirstOrDefault();
                    if (hit != null) return hit;
                }
                catch (Exception) { /* carpeta sin permiso o ruta no válida: se sigue con la siguiente */ }
            }
            return null;
        }
    }
}
