using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Tipo de perfil al que acompaña un fichero de parámetros de generación.</summary>
    public enum ProfileParamKind
    {
        /// <summary>No se puede deducir de la extensión del primer fichero.</summary>
        Unknown,
        /// <summary>.lgn: junto a un .LON (perfil longitudinal).</summary>
        Longitudinal,
        /// <summary>.tgn: junto a un .TRA (perfiles transversales).</summary>
        Cross
    }

    /// <summary>
    /// Contenido de un fichero auxiliar .lgn o .tgn: tres rutas (perfil, eje y superficie o malla) y líneas de valores numéricos separados por
    /// tabuladores. Es una copia de los valores del diálogo con que se generó el perfil, para poder regenerarlo; el programa de referencia no lo necesita para
    /// abrir un perfil. El significado de cada valor solo está deducido (ficha formato_LGN_TGN), así que se entregan sin interpretar.
    /// </summary>
    public sealed class ProfileParamDocument
    {
        public string FileName;
        /// <summary>Las tres primeras líneas tal cual (texto Latin-1, con ANSI o UTF-8 sin distinguir).</summary>
        public readonly List<string> RawPathLines = new List<string>();
        /// <summary>Las tres rutas decodificadas (ANSI o UTF-8; los espacios se conservan): perfil, eje y superficie o malla.</summary>
        public readonly List<string> Paths = new List<string>();
        /// <summary>Una entrada por línea de valores, con los números de la línea en orden.</summary>
        public readonly List<double[]> ValueLines = new List<double[]>();
        /// <summary>Líneas de valores que no son numéricas; su posición es el número de líneas de valores que las preceden.</summary>
        public readonly List<RoadRawLine> RawLines = new List<RoadRawLine>();
        public readonly List<RoadIssue> Issues = new List<RoadIssue>();

        public ProfileParamKind Kind
        {
            get
            {
                if (Paths.Count == 0) return ProfileParamKind.Unknown;
                if (Paths[0].EndsWith(".LON", StringComparison.OrdinalIgnoreCase)) return ProfileParamKind.Longitudinal;
                if (Paths[0].EndsWith(".TRA", StringComparison.OrdinalIgnoreCase)) return ProfileParamKind.Cross;
                return ProfileParamKind.Unknown;
            }
        }
    }

    /// <summary>Lectura de los ficheros auxiliares .lgn y .tgn de generación de perfiles (solo lectura; spec 020).</summary>
    public static class ProfileParamFile
    {
        public static ProfileParamDocument Read(string path) { return Parse(RoadText.ReadAllText(path), path); }

        public static ProfileParamDocument Parse(string text, string fileName)
        {
            var doc = new ProfileParamDocument { FileName = fileName };
            var lines = RoadText.SplitLines(text);
            RoadText.RequireLines(lines, fileName);
            if (lines.Count < 3) throw new RoadFormatException(fileName, 0, "faltan las tres rutas de las primeras líneas");
            for (int i = 0; i < 3; i++)
            {
                doc.RawPathLines.Add(lines[i]);
                doc.Paths.Add(RoadText.DecodeText(lines[i]));
            }
            for (int i = 3; i < lines.Count; i++)
            {
                string[] t = RoadText.Tokenize(lines[i]);
                if (t.Length == 0) continue;
                var v = new double[t.Length];
                bool ok = true;
                for (int k = 0; k < t.Length && ok; k++) ok = RoadText.TryParseNumber(t[k], out v[k]);
                if (ok) { doc.ValueLines.Add(v); continue; }
                doc.Issues.Add(new RoadIssue(fileName, i + 1, "línea de valores no numérica; se conserva sin interpretar"));
                doc.RawLines.Add(new RoadRawLine { Position = doc.ValueLines.Count, Text = lines[i] });
            }
            return doc;
        }
    }
}
