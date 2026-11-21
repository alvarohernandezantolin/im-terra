using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>De dónde sale la BDC que se va a usar.</summary>
    public enum BdcSource { None, Configured, el programa de referencia, Sample }

    /// <summary>BDC elegida por <see cref="BdcLocator.Resolve"/>.</summary>
    public class BdcLocation
    {
        public string Path;
        public BdcSource Source;
        /// <summary>Verdadero si se acaba de crear la BDC de ejemplo propia.</summary>
        public bool Created;
        public List<string> Warnings = new List<string>();
        /// <summary>Motivo por el que no hay BDC (Source = None).</summary>
        public string Error;
    }

    /// <summary>
    /// Dónde está la BDC (spec 010, RF-2): la ruta configurada; si no hay o no existe, la de el programa de referencia
    /// (<c>Config\&lt;idioma&gt;\Puntos\REF.BDC</c>); y si tampoco, una BDC de ejemplo propia que se crea una vez en la carpeta de datos de
    /// IM-Terra y que el usuario puede editar a mano. No se copia ninguna BDC de el programa de referencia. Sin referencias de CAD.
    /// </summary>
    public static class BdcLocator
    {
        public const string SampleFileName = "Codigos.BDC";
        const string RefFileName = "REF.BDC";

        /// <summary>Elige la BDC. Nunca lanza: si no hay ninguna y no se puede crear el ejemplo, <c>Source = None</c> y <c>Error</c> con el motivo.</summary>
        /// <param name="configuredPath">Ruta configurada (puede ser vacía).</param>
        /// <param name="el programa de referenciaConfigRoots">Carpetas <c>Config</c> de las instalaciones de el programa de referencia, por orden de preferencia.</param>
        /// <param name="languages">Subcarpetas de idioma (<c>es</c>, <c>en</c>…), por orden de preferencia.</param>
        /// <param name="dataDir">Carpeta de datos de IM-Terra (<c>%APPDATA%\IMTerra</c>) donde vive la BDC de ejemplo.</param>
        public static BdcLocation Resolve(string configuredPath, IEnumerable<string> el programa de referenciaConfigRoots, IEnumerable<string> languages, string dataDir)
        {
            var res = new BdcLocation();

            if (!string.IsNullOrWhiteSpace(configuredPath))
            {
                if (SafeExists(configuredPath)) { res.Path = configuredPath; res.Source = BdcSource.Configured; return res; }
                res.Warnings.Add("La BDC configurada no existe: " + configuredPath + ". Se busca otra.");
            }

            var langs = (languages ?? new string[0]).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            foreach (string root in el programa de referenciaConfigRoots ?? new string[0])
            {
                if (string.IsNullOrWhiteSpace(root)) continue;
                foreach (string lang in langs)
                {
                    string p = Combine(root, lang, "Puntos", RefFileName);
                    if (p != null && SafeExists(p)) { res.Path = p; res.Source = BdcSource.el programa de referencia; return res; }
                }
            }

            if (string.IsNullOrWhiteSpace(dataDir))
            {
                res.Source = BdcSource.None;
                res.Error = "No hay BDC configurada ni de el programa de referencia y no se conoce la carpeta de datos de IM-Terra para crear una de ejemplo.";
                return res;
            }
            string sample = Combine(dataDir, SampleFileName);
            try
            {
                if (File.Exists(sample)) { res.Path = sample; res.Source = BdcSource.Sample; return res; }
                Directory.CreateDirectory(dataDir);
                File.WriteAllText(sample, SampleText, new System.Text.UTF8Encoding(false));
                res.Path = sample; res.Source = BdcSource.Sample; res.Created = true;
            }
            catch (Exception ex)
            {
                res.Path = null; res.Source = BdcSource.None;
                res.Error = "No se pudo crear la BDC de ejemplo en " + dataDir + ": " + ex.Message;
            }
            return res;
        }

        /// <summary>Carpetas <c>Config</c> de las instalaciones de el programa de referencia (<c>el editor del programa de referencia\REF*\Config</c> en Archivos de programa), la versión más alta primero.</summary>
        public static List<string> Defaultel programa de referenciaRoots()
        {
            var res = new List<string>();
            var bases = new List<string>();
            foreach (var f in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
            {
                string p = Environment.GetFolderPath(f);
                if (!string.IsNullOrEmpty(p) && !bases.Contains(p, StringComparer.OrdinalIgnoreCase)) bases.Add(p);
            }
            foreach (string b in bases)
            {
                string el editor del programa de referencia = Path.Combine(b, "el editor del programa de referencia");
                try
                {
                    if (!Directory.Exists(el editor del programa de referencia)) continue;
                    foreach (string d in Directory.GetDirectories(el editor del programa de referencia, "REF*").OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase))
                    {
                        string cfg = Path.Combine(d, "Config");
                        if (Directory.Exists(cfg)) res.Add(cfg);
                    }
                }
                catch (Exception) { }
            }
            return res;
        }

        /// <summary>Idiomas por orden de preferencia: español, el de la interfaz y luego inglés, portugués y brasileño.</summary>
        public static List<string> DefaultLanguages()
        {
            var res = new List<string> { "es" };
            string ui = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (!string.IsNullOrEmpty(ui) && ui.Length == 2) res.Add(ui.ToLowerInvariant());
            res.AddRange(new[] { "en", "pt", "br" });
            return res.Distinct().ToList();
        }

        static bool SafeExists(string path)
        {
            try { return File.Exists(path); } catch (Exception) { return false; }
        }

        static string Combine(params string[] parts)
        {
            try { return Path.Combine(parts); } catch (Exception) { return null; }
        }

        /// <summary>BDC de ejemplo propia (códigos genéricos, no copiada de el programa de referencia), con el mismo formato de tabuladores que la de el programa de referencia.</summary>
        static readonly string SampleText = string.Join("\r\n", new[]
        {
            "# BDC de ejemplo de IM-Terra. Formato de el programa de referencia: una fila por código, separada por tabuladores.",
            "# codigo | nivel | tipo (P bloque, L linea) | capa | color | bloque o tipo de linea | -3.000 | alzado | 3D | descripcion | escalas planta, alzado y 3D",
            "# Los codigos admiten * y ? como comodines. Edite este fichero a mano o indique otra BDC en las opciones.",
            "BORDE|  2|L|BORDE|  1|Continuous|-3.000| | | |1.000|1.000|1.000",
            "EJE*|  3|L|EJE|  5|Continuous|-3.000| | | |1.000|1.000|1.000",
            "MURO|  2|L|MURO|  7|Continuous|-3.000| | | |1.000|1.000|1.000",
            "CAMINO|  2|L|CAMINO|  8|Continuous|-3.000| | | |1.000|1.000|1.000",
            "CERCA|  2|L|CERCA|  3|Continuous|-3.000| | | |1.000|1.000|1.000",
            "TALUD|  2|L|TALUD|  6|Continuous|-3.000| | | |1.000|1.000|1.000",
            "AGUA|  2|L|AGUA|  5|Continuous|-3.000| | | |1.000|1.000|1.000",
            "ARBOL|  1|P|ARBOLES|  3|Arbol|-3.000|-|-| |1.000|1.000|1.000",
            "POSTE|  1|P|POSTES|  2|Poste|-3.000|-|-| |1.000|1.000|1.000",
        }.Select(l => l.Replace('|', '\t'))) + "\r\n";
    }
}
