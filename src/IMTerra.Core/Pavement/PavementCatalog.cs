using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Un material de la librería de materiales (spec 032b1, RF-3): color, factores de compactación y esponjamiento, nombre y abreviatura.</summary>
    public sealed class PavementMaterial
    {
        public int Color;
        public double Compaction = 1, Swelling = 1;
        public string Name = "", Code = "";
    }

    /// <summary>Librería de materiales de las capas de firme.</summary>
    public sealed class MaterialLibrary
    {
        public readonly List<PavementMaterial> Items = new List<PavementMaterial>();

        /// <summary>Material por abreviatura (sin distinguir mayúsculas); null si no existe.</summary>
        public PavementMaterial FindByCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            return Items.FirstOrDefault(m => string.Equals(m.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Material por nombre (sin distinguir mayúsculas); null si no existe.</summary>
        public PavementMaterial FindByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return Items.FirstOrDefault(m => string.Equals(m.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Lectura de la librería de materiales (spec 032b1, RF-3; <c>Config\&lt;idioma&gt;\Secciones</c> de la instalación de referencia): ASCII Latin-1, una línea por material
    /// <c>color,compactación,esponjamiento,nombre,abreviatura</c>. Solo se lee; el fichero no se copia al repositorio.
    /// </summary>
    public static class MtrFile
    {
        public static MaterialLibrary Read(string path) { return Parse(RoadText.ReadAllText(path), path); }

        public static MaterialLibrary Parse(string text, string fileName)
        {
            var lib = new MaterialLibrary();
            var lines = RoadText.SplitLines(text ?? "");
            for (int i = 0; i < lines.Count; i++)
            {
                string l = lines[i].Trim();
                if (l.Length == 0 || l[0] == '*') continue;
                string[] f = l.Split(',');
                if (f.Length < 5) throw new RoadFormatException(fileName, i + 1, "se esperaban «color,compactación,esponjamiento,nombre,abreviatura»");
                int color;
                if (!int.TryParse(f[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out color)) throw new RoadFormatException(fileName, i + 1, "color no válido: " + f[0].Trim());
                var m = new PavementMaterial
                {
                    Color = color,
                    Compaction = RoadText.ParseNumber(f[1].Trim(), fileName, i + 1, "factor de compactación"),
                    Swelling = RoadText.ParseNumber(f[2].Trim(), fileName, i + 1, "factor de esponjamiento"),
                    Code = f[f.Length - 1].Trim(),
                    Name = string.Join(",", f.Skip(3).Take(f.Length - 4)).Trim()
                };
                lib.Items.Add(m);
            }
            return lib;
        }
    }

    /// <summary>Una capa de una sección del catálogo: abreviatura del material y espesor (m).</summary>
    public sealed class CatalogLayer
    {
        public string Code = "";
        public double Thickness;
    }

    /// <summary>Una sección de firme del catálogo (por ejemplo <c>T00-E3-0033</c>): capas de arriba abajo.</summary>
    public sealed class CatalogSection
    {
        public string Code = "";
        public readonly List<CatalogLayer> Layers = new List<CatalogLayer>();
        public double TotalThickness { get { return Layers.Sum(l => l.Thickness); } }
    }

    /// <summary>Catálogo de firmes (normativa y secciones).</summary>
    public sealed class FirmCatalog
    {
        public string Normative = "";
        public readonly List<CatalogSection> Sections = new List<CatalogSection>();

        /// <summary>Sección por código (sin distinguir mayúsculas); null si no existe.</summary>
        public CatalogSection Find(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            return Sections.FirstOrDefault(s => string.Equals(s.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Lectura del catálogo de firmes <c>firmes.cat</c> (spec 032b1, RF-3; <c>Config\&lt;idioma&gt;\Secciones</c> de la instalación de referencia): ASCII, primera línea <c>*Normativa: …</c> y
    /// una fila <c>código,abreviatura espesor,abreviatura espesor,…</c> por sección. Solo se lee; el fichero no se copia al repositorio.
    /// </summary>
    public static class CatFile
    {
        public static FirmCatalog Read(string path) { return Parse(RoadText.ReadAllText(path), path); }

        /// <summary>
        /// Aplica una sección del catálogo a un vector: sustituye sus capas por las de la sección (nombre del material de la librería, abreviatura y espesor).
        /// Devuelve los avisos: abreviatura que no está en la librería (se usa la abreviatura como nombre) o suma de espesores mayor que el firme de la sección tipo.
        /// </summary>
        /// <exception cref="ArgumentException">Sección inexistente o vector nulo.</exception>
        public static List<string> Apply(FirmCatalog catalog, string code, MaterialLibrary library, PlatformVector vector, double firmThickness)
        {
            if (vector == null) throw new ArgumentException("falta el vector");
            var sec = catalog == null ? null : catalog.Find(code);
            if (sec == null) throw new ArgumentException("La sección «" + code + "» no está en el catálogo.");
            var warnings = new List<string>();
            var layers = new List<PavementLayer>();
            foreach (var l in sec.Layers)
            {
                var m = library == null ? null : library.FindByCode(l.Code);
                if (m == null) warnings.Add("El material «" + l.Code + "» no está en la librería de materiales.");
                layers.Add(new PavementLayer(m == null ? l.Code : m.Name, l.Code, l.Thickness));
            }
            if (sec.TotalThickness > firmThickness + 1e-9)
                warnings.Add("La suma de los espesores de «" + sec.Code + "» (" + sec.TotalThickness.ToString("0.###", CultureInfo.CurrentCulture) + ") es mayor que el espesor del firme (" + firmThickness.ToString("0.###", CultureInfo.CurrentCulture) + ").");
            vector.Layers.Clear();
            vector.Layers.AddRange(layers);
            return warnings;
        }

        public static FirmCatalog Parse(string text, string fileName)
        {
            var cat = new FirmCatalog();
            var lines = RoadText.SplitLines(text ?? "");
            for (int i = 0; i < lines.Count; i++)
            {
                string l = lines[i].Trim();
                if (l.Length == 0) continue;
                if (l[0] == '*')
                {
                    int c = l.IndexOf(':');
                    if (c >= 0 && l.StartsWith("*Normativa", StringComparison.OrdinalIgnoreCase)) cat.Normative = l.Substring(c + 1).Trim();
                    continue;
                }
                string[] f = l.Split(',');
                if (f.Length < 2) throw new RoadFormatException(fileName, i + 1, "la sección «" + f[0].Trim() + "» no tiene capas");
                var s = new CatalogSection { Code = f[0].Trim() };
                for (int k = 1; k < f.Length; k++)
                {
                    string[] t = f[k].Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (t.Length != 2) throw new RoadFormatException(fileName, i + 1, "capa no válida «" + f[k].Trim() + "» (se esperaba «abreviatura espesor»)");
                    double th = RoadText.ParseNumber(t[1], fileName, i + 1, "espesor");
                    if (!(th > 0)) throw new RoadFormatException(fileName, i + 1, "el espesor de la capa «" + t[0] + "» debe ser positivo");
                    s.Layers.Add(new CatalogLayer { Code = t[0], Thickness = th });
                }
                cat.Sections.Add(s);
            }
            return cat;
        }
    }
}
