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
    }
}
