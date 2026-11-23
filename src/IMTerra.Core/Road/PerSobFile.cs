using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Una fila de un fichero de peraltes (.PER): PK y los dos valores del diagrama de peraltes.</summary>
    public sealed class PerRow
    {
        public double Pk;
        /// <summary>Primer valor tras el PK (peralte o pendiente transversal a la izquierda, en %; unidad y convención de signo por verificar).</summary>
        public double Left;
        /// <summary>Segundo valor tras el PK (a la derecha).</summary>
        public double Right;
        /// <summary>Marca opcional al final de la fila (en los ejemplos solo «B», en tramos de bombeo); null si no hay.</summary>
        public string Mark;
        public int Line;
    }

    /// <summary>Contenido de un fichero de peraltes de el programa de referencia (.PER). Solo lectura (spec 020).</summary>
    public sealed class PerDocument
    {
        public string FileName;
        public readonly List<PerRow> Rows = new List<PerRow>();
        public readonly List<RoadRawLine> RawLines = new List<RoadRawLine>();
        public readonly List<RoadIssue> Issues = new List<RoadIssue>();
    }

    /// <summary>Una fila de un fichero de sobreanchos (.SOB): PK y dos valores (m).</summary>
    public sealed class SobRow
    {
        public double Pk;
        /// <summary>Segundo campo (sobreancho a la izquierda según la ficha; por verificar).</summary>
        public double Left;
        /// <summary>Tercer campo (sobreancho a la derecha).</summary>
        public double Right;
        public int Line;
    }

    /// <summary>Contenido de un fichero de sobreanchos de el programa de referencia (.SOB). Solo lectura (spec 020).</summary>
    public sealed class SobDocument
    {
        public string FileName;
        public readonly List<SobRow> Rows = new List<SobRow>();
        public readonly List<RoadRawLine> RawLines = new List<RoadRawLine>();
        public readonly List<RoadIssue> Issues = new List<RoadIssue>();
    }

    /// <summary>Lectura de ficheros de peraltes .PER.</summary>
    public static partial class PerFile
    {
        public static PerDocument Read(string path) { return Parse(RoadText.ReadAllText(path), path); }

        public static PerDocument Parse(string text, string fileName)
        {
            var doc = new PerDocument { FileName = fileName };
            var lines = RoadText.SplitLines(text);
            RoadText.RequireLines(lines, fileName);
            for (int i = 0; i < lines.Count; i++)
            {
                int ln = i + 1;
                string[] t = RoadText.Tokenize(lines[i]);
                if (t.Length == 0) continue;
                if (t.Length != 3 && t.Length != 4)
                {
                    doc.Issues.Add(new RoadIssue(fileName, ln, "línea no reconocida (" + t.Length + " campos); se conserva sin interpretar"));
                    doc.RawLines.Add(new RoadRawLine { Position = doc.Rows.Count, Text = lines[i] });
                    continue;
                }
                var r = new PerRow
                {
                    Pk = RoadText.ParseNumber(t[0], fileName, ln, "PK"),
                    Left = RoadText.ParseNumber(t[1], fileName, ln, "valor izquierdo"),
                    Right = RoadText.ParseNumber(t[2], fileName, ln, "valor derecho"),
                    Line = ln
                };
                if (t.Length == 4)
                {
                    r.Mark = t[3];
                    if (r.Mark != "B") doc.Issues.Add(new RoadIssue(fileName, ln, "marca de fila no reconocida: '" + r.Mark + "'"));
                }
                doc.Rows.Add(r);
            }
            if (doc.Rows.Count == 0) throw new RoadFormatException(fileName, 0, "el fichero no contiene filas");
            return doc;
        }
    }

    /// <summary>Lectura de ficheros de sobreanchos .SOB.</summary>
    public static partial class SobFile
    {
        public static SobDocument Read(string path) { return Parse(RoadText.ReadAllText(path), path); }

        public static SobDocument Parse(string text, string fileName)
        {
            var doc = new SobDocument { FileName = fileName };
            var lines = RoadText.SplitLines(text);
            RoadText.RequireLines(lines, fileName);
            for (int i = 0; i < lines.Count; i++)
            {
                int ln = i + 1;
                string[] t = RoadText.Tokenize(lines[i]);
                if (t.Length == 0) continue;
                if (t.Length != 3)
                {
                    doc.Issues.Add(new RoadIssue(fileName, ln, "línea no reconocida (" + t.Length + " campos); se conserva sin interpretar"));
                    doc.RawLines.Add(new RoadRawLine { Position = doc.Rows.Count, Text = lines[i] });
                    continue;
                }
                doc.Rows.Add(new SobRow
                {
                    Pk = RoadText.ParseNumber(t[0], fileName, ln, "PK"),
                    Left = RoadText.ParseNumber(t[1], fileName, ln, "valor izquierdo"),
                    Right = RoadText.ParseNumber(t[2], fileName, ln, "valor derecho"),
                    Line = ln
                });
            }
            if (doc.Rows.Count == 0) throw new RoadFormatException(fileName, 0, "el fichero no contiene filas");
            return doc;
        }
    }
}
