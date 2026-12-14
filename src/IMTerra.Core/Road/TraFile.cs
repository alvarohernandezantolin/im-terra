using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Una intersección de un perfil transversal con el terreno (o con otra capa).</summary>
    public sealed class TraPoint
    {
        /// <summary>Distancia al eje (m): negativa a la izquierda, positiva a la derecha.</summary>
        public double Offset;
        /// <summary>Cota (m).</summary>
        public double Elevation;
        /// <summary>Nombre de la capa o fuente cortada tal cual (p. ej. «REF»); null si la línea no lleva.</summary>
        public string Layer;
        /// <summary>Línea del fichero de origen (1…); 0 si no viene de un fichero.</summary>
        public int Line;
    }

    /// <summary>Un perfil transversal: las líneas consecutivas del fichero con el mismo PK.</summary>
    public sealed class TraProfile
    {
        public double Pk;
        /// <summary>Esviaje del corte en grados centesimales (-100 a 100; 0 = normal al eje). Solo lo usan los .TRE (spec 037); un .TRA lo ignora.</summary>
        public double Skew;
        public readonly List<TraPoint> Points = new List<TraPoint>();
    }

    /// <summary>Contenido de un fichero de perfiles transversales de el programa de referencia (.TRA).</summary>
    public sealed class TraDocument
    {
        public string FileName;
        /// <summary>Líneas de cabecera <c>*ruta</c> tal cual (0 a 2: eje y/o superficie).</summary>
        public readonly List<string> HeaderLines = new List<string>();
        public readonly List<TraProfile> Profiles = new List<TraProfile>();
        /// <summary>Líneas no reconocidas; su posición es el número de puntos (de todos los perfiles) que las preceden.</summary>
        public readonly List<RoadRawLine> RawLines = new List<RoadRawLine>();
        public readonly List<RoadIssue> Issues = new List<RoadIssue>();

        public string EjePath { get { return RoadHeader.GetEjePath(HeaderLines); } }
        public string SurfacePath { get { return RoadHeader.GetSurfacePath(HeaderLines); } }
        public void SetEjePath(string path) { RoadHeader.SetEjePath(HeaderLines, path); }
        public void SetSurfacePath(string path) { RoadHeader.SetSurfacePath(HeaderLines, path); }
    }

    /// <summary>Lectura y escritura de ficheros de perfiles transversales .TRA de el programa de referencia (spec 020).</summary>
    public static class TraFile
    {
        public static TraDocument Read(string path)
        {
            return Parse(RoadText.ReadAllText(path), path);
        }

        public static TraDocument Parse(string text, string fileName)
        {
            var doc = new TraDocument { FileName = fileName };
            var lines = RoadText.SplitLines(text);
            RoadText.RequireLines(lines, fileName);
            int points = 0;
            TraProfile current = null;
            for (int i = 0; i < lines.Count; i++)
            {
                int ln = i + 1;
                string line = lines[i];
                if (line.Trim().Length == 0) continue;
                if (line[0] == '*')
                {
                    if (points == 0 && doc.RawLines.Count == 0) { doc.HeaderLines.Add(line); continue; }
                    doc.Issues.Add(new RoadIssue(fileName, ln, "línea marcada con * tras los datos (¿perfil incompleto?); se conserva sin interpretar"));
                    doc.RawLines.Add(new RoadRawLine { Position = points, Text = line });
                    continue;
                }
                string[] t; int end;
                if (!RoadText.ScanTokens(line, 3, out t, out end))
                {
                    doc.Issues.Add(new RoadIssue(fileName, ln, "línea no reconocida; se conserva sin interpretar"));
                    doc.RawLines.Add(new RoadRawLine { Position = points, Text = line });
                    continue;
                }
                double pk = RoadText.ParseNumber(t[0], fileName, ln, "PK");
                var p = new TraPoint
                {
                    Offset = RoadText.ParseNumber(t[1], fileName, ln, "desplazamiento"),
                    Elevation = RoadText.ParseNumber(t[2], fileName, ln, "cota"),
                    Line = ln
                };
                string rest = line.Substring(end);
                p.Layer = rest.Length == 0 ? null : rest.Substring(1);
                if (current == null || current.Pk != pk)
                {
                    current = new TraProfile { Pk = pk };
                    doc.Profiles.Add(current);
                }
                current.Points.Add(p);
                points++;
            }
            if (points == 0) throw new RoadFormatException(fileName, 0, "el fichero no contiene puntos");
            return doc;
        }

        /// <summary>
        /// Texto con el formato que escribe el programa de referencia: las líneas de cabecera tal cual y después, por cada perfil y punto,
        /// <c>%8.3f%9.3f%9.3f</c> y, si hay capa, un espacio y la capa; CRLF y salto de línea final.
        /// </summary>
        /// <exception cref="ArgumentException">Modelo incoherente: sin perfiles, perfiles sin puntos, PK que decrecen entre perfiles,
        /// desplazamientos que decrecen dentro de un perfil, valores no finitos o textos con saltos de línea.</exception>
        public static string ToText(TraDocument doc)
        {
            Validate(doc);
            var flatPk = new List<double>();
            var flat = new List<TraPoint>();
            foreach (var pr in doc.Profiles)
                foreach (var p in pr.Points) { flatPk.Add(pr.Pk); flat.Add(p); }
            var sb = new StringBuilder();
            foreach (string h in doc.HeaderLines) sb.Append(h).Append("\r\n");
            RoadText.AppendRecords(sb, flat.Count, doc.RawLines, i =>
            {
                var p = flat[i];
                string line = RoadText.FormatFixed(flatPk[i], 8, 3) + RoadText.FormatFixed(p.Offset, 9, 3) + RoadText.FormatFixed(p.Elevation, 9, 3);
                return p.Layer == null ? line : line + " " + p.Layer;
            });
            return sb.ToString();
        }

        /// <summary>Escribe el fichero (atómico; no sobrescribe un fichero existente salvo que se pida).</summary>
        public static void Write(TraDocument doc, string path, bool overwrite)
        {
            RoadText.WriteNew(path, ToText(doc), overwrite);
        }

        static void Validate(TraDocument doc)
        {
            if (doc.Profiles.Count == 0) throw new ArgumentException("el modelo no tiene perfiles");
            foreach (string h in doc.HeaderLines)
                if (h == null || h.Length == 0 || h[0] != '*' || h.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                    throw new ArgumentException("línea de cabecera no válida (debe empezar por * y no tener saltos de línea): '" + h + "'");
            for (int i = 0; i < doc.Profiles.Count; i++)
            {
                var pr = doc.Profiles[i];
                string at = " en el perfil " + (i + 1);
                if (double.IsNaN(pr.Pk) || double.IsInfinity(pr.Pk)) throw new ArgumentException("valor no finito en PK" + at);
                if (pr.Points.Count == 0) throw new ArgumentException("el perfil " + (i + 1) + " está sin puntos");
                if (i > 0 && pr.Pk < doc.Profiles[i - 1].Pk)
                    throw new ArgumentException("el PK decrece" + at + " (" + pr.Pk.ToString("R", CultureInfo.InvariantCulture) + " tras "
                        + doc.Profiles[i - 1].Pk.ToString("R", CultureInfo.InvariantCulture) + ")");
                for (int j = 0; j < pr.Points.Count; j++)
                {
                    var p = pr.Points[j];
                    string pat = " en el punto " + (j + 1) + " del perfil " + (i + 1);
                    if (double.IsNaN(p.Offset) || double.IsInfinity(p.Offset)) throw new ArgumentException("valor no finito en el desplazamiento" + pat);
                    if (double.IsNaN(p.Elevation) || double.IsInfinity(p.Elevation)) throw new ArgumentException("valor no finito en la cota" + pat);
                    if (p.Layer != null && p.Layer.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                        throw new ArgumentException("la capa no puede contener saltos de línea" + pat);
                    if (j > 0 && p.Offset < pr.Points[j - 1].Offset)
                        throw new ArgumentException("el desplazamiento decrece" + pat + " (" + p.Offset.ToString("R", CultureInfo.InvariantCulture)
                            + " tras " + pr.Points[j - 1].Offset.ToString("R", CultureInfo.InvariantCulture) + ")");
                }
            }
        }
    }
}
