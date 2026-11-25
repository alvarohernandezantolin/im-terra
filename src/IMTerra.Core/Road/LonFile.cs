using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Línea de un fichero del vial que no encaja en ninguna estructura conocida; se conserva tal cual.</summary>
    public sealed class RoadRawLine
    {
        /// <summary>Número de registros de datos que la preceden (0 = antes del primero).</summary>
        public int Position;
        public string Text;
    }

    /// <summary>Un punto del perfil longitudinal del terreno.</summary>
    public sealed class LonPoint
    {
        /// <summary>Distancia al origen del eje (m).</summary>
        public double Pk;
        /// <summary>Cota del terreno (m).</summary>
        public double Elevation;
        /// <summary>Comentario tal cual (p. ej. «REF», «Punto Singular,REF»); null si la línea no lleva comentario.</summary>
        public string Comment;
        /// <summary>Línea del fichero de origen (1…); 0 si no viene de un fichero.</summary>
        public int Line;
    }

    /// <summary>Contenido de un fichero de perfil longitudinal de el programa de referencia (.LON).</summary>
    public sealed class LonDocument
    {
        public string FileName;
        /// <summary>Líneas de cabecera <c>*ruta</c> tal cual (texto Latin-1, con el asterisco): normalmente el eje y la superficie.</summary>
        public readonly List<string> HeaderLines = new List<string>();
        public readonly List<LonPoint> Points = new List<LonPoint>();
        public readonly List<RoadRawLine> RawLines = new List<RoadRawLine>();
        public readonly List<RoadIssue> Issues = new List<RoadIssue>();

        /// <summary>Ruta del eje (la línea de cabecera con extensión .EJE) ya decodificada; null si no hay.</summary>
        public string EjePath { get { return RoadHeader.GetEjePath(HeaderLines); } }
        /// <summary>Ruta de la superficie (la línea de cabecera que no es del eje) ya decodificada; null si no hay.</summary>
        public string SurfacePath { get { return RoadHeader.GetSurfacePath(HeaderLines); } }
        /// <summary>Fija la ruta del eje con las reglas de el programa de referencia (espacios como «|», ANSI como la escribe el programa de referencia).</summary>
        public void SetEjePath(string path) { RoadHeader.SetEjePath(HeaderLines, path); }
        /// <summary>Fija la ruta de la superficie con las reglas de el programa de referencia (espacios como «|», UTF-8 como la escribe el programa de referencia).</summary>
        public void SetSurfacePath(string path) { RoadHeader.SetSurfacePath(HeaderLines, path); }
    }

    /// <summary>Lectura y escritura de ficheros de perfil longitudinal .LON de el programa de referencia (spec 020).</summary>
    public static class LonFile
    {
        public static LonDocument Read(string path)
        {
            return Parse(RoadText.ReadAllText(path), path);
        }

        public static LonDocument Parse(string text, string fileName)
        {
            var doc = new LonDocument { FileName = fileName };
            var lines = RoadText.SplitLines(text);
            RoadText.RequireLines(lines, fileName);
            for (int i = 0; i < lines.Count; i++)
            {
                int ln = i + 1;
                string line = lines[i];
                if (line.Trim().Length == 0) continue;
                if (line[0] == '*')
                {
                    if (doc.Points.Count == 0 && doc.RawLines.Count == 0) { doc.HeaderLines.Add(line); continue; }
                    doc.Issues.Add(new RoadIssue(fileName, ln, "línea de comentario tras los datos; se conserva sin interpretar"));
                    doc.RawLines.Add(new RoadRawLine { Position = doc.Points.Count, Text = line });
                    continue;
                }
                string[] t; int end;
                if (!RoadText.ScanTokens(line, 2, out t, out end))
                {
                    doc.Issues.Add(new RoadIssue(fileName, ln, "línea no reconocida; se conserva sin interpretar"));
                    doc.RawLines.Add(new RoadRawLine { Position = doc.Points.Count, Text = line });
                    continue;
                }
                var p = new LonPoint
                {
                    Pk = RoadText.ParseNumber(t[0], fileName, ln, "PK"),
                    Elevation = RoadText.ParseNumber(t[1], fileName, ln, "cota"),
                    Line = ln
                };
                string rest = line.Substring(end);
                p.Comment = rest.Length == 0 ? null : rest.Substring(1); // el comentario va tras un único espacio
                doc.Points.Add(p);
            }
            if (doc.Points.Count == 0) throw new RoadFormatException(fileName, 0, "el fichero no contiene puntos");
            return doc;
        }

        /// <summary>
        /// Texto con el formato que escribe el programa de referencia: las líneas de cabecera tal cual y después <c>%8.3f%9.3f</c> y, si hay comentario,
        /// un espacio y el comentario; CRLF y salto de línea final.
        /// </summary>
        /// <exception cref="ArgumentException">Modelo incoherente: sin puntos, PK que decrecen (los repetidos valen), valores no finitos,
        /// comentarios o cabeceras con saltos de línea o cabeceras sin asterisco.</exception>
        public static string ToText(LonDocument doc)
        {
            Validate(doc);
            var sb = new StringBuilder();
            foreach (string h in doc.HeaderLines) sb.Append(h).Append("\r\n");
            RoadText.AppendRecords(sb, doc.Points.Count, doc.RawLines, i =>
            {
                var p = doc.Points[i];
                string line = RoadText.FormatFixed(p.Pk, 8, 3) + RoadText.FormatFixed(p.Elevation, 9, 3);
                return p.Comment == null ? line : line + " " + p.Comment;
            });
            return sb.ToString();
        }

        /// <summary>Escribe el fichero (atómico; no sobrescribe un fichero existente salvo que se pida).</summary>
        public static void Write(LonDocument doc, string path, bool overwrite)
        {
            RoadText.WriteNew(path, ToText(doc), overwrite);
        }

        static void Validate(LonDocument doc)
        {
            if (doc.Points.Count == 0) throw new ArgumentException("el perfil no tiene puntos");
            foreach (string h in doc.HeaderLines)
                if (h == null || h.Length == 0 || h[0] != '*' || h.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                    throw new ArgumentException("línea de cabecera no válida (debe empezar por * y no tener saltos de línea): '" + h + "'");
            for (int i = 0; i < doc.Points.Count; i++)
            {
                var p = doc.Points[i];
                string at = " en el punto " + (i + 1);
                if (double.IsNaN(p.Pk) || double.IsInfinity(p.Pk)) throw new ArgumentException("valor no finito en PK" + at);
                if (double.IsNaN(p.Elevation) || double.IsInfinity(p.Elevation)) throw new ArgumentException("valor no finito en cota" + at);
                if (p.Comment != null && p.Comment.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                    throw new ArgumentException("el comentario no puede contener saltos de línea" + at);
                if (i > 0 && p.Pk < doc.Points[i - 1].Pk)
                    throw new ArgumentException("el PK decrece" + at + " (" + p.Pk.ToString("R", CultureInfo.InvariantCulture) + " tras "
                        + doc.Points[i - 1].Pk.ToString("R", CultureInfo.InvariantCulture) + ")");
            }
        }
    }
}
