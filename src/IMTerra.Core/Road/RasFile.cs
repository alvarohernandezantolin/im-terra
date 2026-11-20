using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Variante de columnas de un fichero .RAS.</summary>
    public enum RasLayout
    {
        /// <summary>PK, cota, parámetro del acuerdo, tangente, flecha y letra de tipo (con dos campos más tras la letra si el acuerdo es asimétrico).</summary>
        SixColumns,
        /// <summary>Solo PK y cota (la variante corta que escribe el editor de nubes de puntos).</summary>
        TwoColumns
    }

    /// <summary>Un vértice de la rasante (punto de intersección de las alineaciones rectas) con su acuerdo vertical.</summary>
    public sealed class RasVertex
    {
        /// <summary>PK del vértice (m).</summary>
        public double Pk;
        /// <summary>Cota de la rasante en el vértice (m).</summary>
        public double Elevation;
        /// <summary>Parámetro del acuerdo: Kv (parabólico) o radio (circular); 0 si no hay acuerdo.</summary>
        public double Parameter;
        /// <summary>Tangente del acuerdo (m): media longitud del acuerdo en proyección.</summary>
        public double Tangent;
        /// <summary>Flecha del acuerdo (m).</summary>
        public double Sag;
        /// <summary>Tipo de acuerdo tal como aparece en el fichero: «P» parabólico, «C» circular; vacío en la variante de dos columnas.</summary>
        public string Kind = "";
        /// <summary>True si el acuerdo es asimétrico: la rama de salida tiene su propio parámetro y tangente.</summary>
        public bool HasExit;
        /// <summary>Parámetro de la rama de salida (solo si <see cref="HasExit"/>).</summary>
        public double ExitParameter;
        /// <summary>Tangente de la rama de salida (solo si <see cref="HasExit"/>).</summary>
        public double ExitTangent;
        /// <summary>Línea del fichero de origen (1…); 0 si el vértice no viene de un fichero.</summary>
        public int Line;
    }

    /// <summary>Línea de un .RAS que no encaja en ninguna estructura conocida; se conserva tal cual.</summary>
    public sealed class RasRawLine
    {
        /// <summary>Número de vértices que la preceden (0 = antes del primero).</summary>
        public int Position;
        public string Text;
    }

    /// <summary>Contenido de un fichero de rasante de el programa de referencia (.RAS).</summary>
    public sealed class RasDocument
    {
        public string FileName;
        public RasLayout Layout = RasLayout.SixColumns;
        public readonly List<RasVertex> Vertices = new List<RasVertex>();
        public readonly List<RasRawLine> RawLines = new List<RasRawLine>();
        /// <summary>Avisos de lectura (líneas desconocidas, letras de tipo no conocidas...).</summary>
        public readonly List<RoadIssue> Issues = new List<RoadIssue>();
    }

    /// <summary>Lectura (y escritura) de ficheros de rasante .RAS de el programa de referencia (spec 020).</summary>
    public static class RasFile
    {
        /// <summary>Lee un fichero .RAS. Errores de estructura: <see cref="RoadFormatException"/>; el resto, avisos en <see cref="RasDocument.Issues"/>.</summary>
        public static RasDocument Read(string path)
        {
            return Parse(RoadText.ReadAllText(path), path);
        }

        /// <summary>Interpreta el texto de un fichero .RAS.</summary>
        /// <param name="text">Contenido (texto Latin-1; CRLF o LF).</param>
        /// <param name="fileName">Nombre o ruta para los mensajes; puede ser null.</param>
        public static RasDocument Parse(string text, string fileName)
        {
            var doc = new RasDocument { FileName = fileName };
            var lines = RoadText.SplitLines(text);
            RoadText.RequireLines(lines, fileName);
            bool layoutKnown = false;
            for (int i = 0; i < lines.Count; i++)
            {
                int ln = i + 1;
                string line = lines[i];
                string[] t = RoadText.Tokenize(line);
                if (t.Length == 0) continue;

                var v = new RasVertex { Line = ln };
                bool twoCols = t.Length == 2;
                if (t.Length == 2 || t.Length == 5 || t.Length == 6 || t.Length == 8)
                {
                    v.Pk = RoadText.ParseNumber(t[0], fileName, ln, "PK");
                    v.Elevation = RoadText.ParseNumber(t[1], fileName, ln, "cota");
                    if (t.Length >= 5)
                    {
                        v.Parameter = RoadText.ParseNumber(t[2], fileName, ln, "parámetro del acuerdo");
                        v.Tangent = RoadText.ParseNumber(t[3], fileName, ln, "tangente");
                        v.Sag = RoadText.ParseNumber(t[4], fileName, ln, "flecha");
                    }
                    if (t.Length >= 6) v.Kind = t[5];
                    if (t.Length == 8)
                    {
                        v.HasExit = true;
                        v.ExitParameter = RoadText.ParseNumber(t[6], fileName, ln, "parámetro de salida");
                        v.ExitTangent = RoadText.ParseNumber(t[7], fileName, ln, "tangente de salida");
                    }
                    if (t.Length == 5)
                        doc.Issues.Add(new RoadIssue(fileName, ln, "línea de cinco campos, sin letra de tipo de acuerdo"));
                    else if (t.Length >= 6 && v.Kind != "P" && v.Kind != "C")
                        doc.Issues.Add(new RoadIssue(fileName, ln, "letra de tipo de acuerdo no reconocida: '" + v.Kind + "'"));

                    if (!layoutKnown) { doc.Layout = twoCols ? RasLayout.TwoColumns : RasLayout.SixColumns; layoutKnown = true; }
                    else if (twoCols != (doc.Layout == RasLayout.TwoColumns))
                        doc.Issues.Add(new RoadIssue(fileName, ln, "el número de campos no coincide con el del resto del fichero"));
                    doc.Vertices.Add(v);
                }
                else
                {
                    doc.Issues.Add(new RoadIssue(fileName, ln, "línea no reconocida (" + t.Length + " campos); se conserva sin interpretar"));
                    doc.RawLines.Add(new RasRawLine { Position = doc.Vertices.Count, Text = line });
                }
            }
            if (doc.Vertices.Count == 0) throw new RoadFormatException(fileName, 0, "el fichero no contiene vértices");
            return doc;
        }

        /// <summary>
        /// Texto del fichero con el formato que escribe el programa de referencia: campos de ancho fijo pegados (<c>%13.6f%12.6f%10.3f%9.3f%9.3f</c>,
        /// un espacio y la letra de tipo; <c>%9.3f%9.3f</c> más si el acuerdo es asimétrico; o <c>%10.3f%9.3f</c> y un espacio en la
        /// variante de dos columnas), con CRLF y salto de línea final. Un vértice sin letra de tipo se escribe como «P».
        /// </summary>
        public static string ToText(RasDocument doc)
        {
            var sb = new System.Text.StringBuilder();
            var raws = new List<RasRawLine>(doc.RawLines);
            int next = 0;
            int n = doc.Vertices.Count;
            for (int i = 0; i <= n; i++)
            {
                while (next < raws.Count && (raws[next].Position <= i || i == n))
                {
                    sb.Append(raws[next].Text).Append("\r\n");
                    next++;
                }
                if (i == n) break;
                sb.Append(VertexLine(doc.Layout, doc.Vertices[i])).Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Escribe el fichero (atómico; no sobrescribe un fichero existente salvo que se pida: ver <see cref="RoadText.WriteNew"/>).</summary>
        public static void Write(RasDocument doc, string path, bool overwrite)
        {
            RoadText.WriteNew(path, ToText(doc), overwrite);
        }

        static string VertexLine(RasLayout layout, RasVertex v)
        {
            if (layout == RasLayout.TwoColumns)
                return RoadText.FormatFixed(v.Pk, 10, 3) + RoadText.FormatFixed(v.Elevation, 9, 3) + " ";
            string line = RoadText.FormatFixed(v.Pk, 13, 6) + RoadText.FormatFixed(v.Elevation, 12, 6)
                + RoadText.FormatFixed(v.Parameter, 10, 3) + RoadText.FormatFixed(v.Tangent, 9, 3) + RoadText.FormatFixed(v.Sag, 9, 3)
                + " " + (string.IsNullOrEmpty(v.Kind) ? "P" : v.Kind);
            if (v.HasExit) line += RoadText.FormatFixed(v.ExitParameter, 9, 3) + RoadText.FormatFixed(v.ExitTangent, 9, 3);
            return line;
        }
    }
}
