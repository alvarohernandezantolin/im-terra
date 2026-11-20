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
    }
}
