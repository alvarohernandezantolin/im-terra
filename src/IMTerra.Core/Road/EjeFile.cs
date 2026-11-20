using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Un punto singular del eje en planta: el inicio de un elemento (recta, arco o clotoide).</summary>
    public sealed class EjeElement
    {
        /// <summary>Distancia al origen incluyendo el PK inicial (m).</summary>
        public double Pk;
        public double X;
        public double Y;
        /// <summary>Azimut al inicio del elemento, en grados centesimales (gon) desde el Norte en sentido horario.</summary>
        public double Azimuth;
        /// <summary>Parámetro A de la clotoide (m); 0 si el elemento no es una clotoide.</summary>
        public double ClothoidParameter;
        /// <summary>Radio con signo (m): 0 = recta o extremo libre de una clotoide; positivo giro a derechas, negativo a izquierdas.</summary>
        public double Radius;
        /// <summary>Línea del fichero de origen (1…); 0 si no viene de un fichero.</summary>
        public int Line;
    }

    /// <summary>Una línea del bloque de alineaciones que sigue a los elementos del .EJE (campos separados por tabuladores).</summary>
    public class EjeAlignment
    {
        /// <summary>Código de tipo (primer campo); -1 si no es un número entero.</summary>
        public int Code = -1;
        /// <summary>Texto original de la línea (sin terminador).</summary>
        public string RawLine;
        /// <summary>Línea del fichero de origen (1…); 0 si no viene de un fichero.</summary>
        public int Line;
    }

    /// <summary>Contenido de un fichero de eje en planta de el programa de referencia (.EJE).</summary>
    public sealed class EjeDocument
    {
        public string FileName;
        /// <summary>True si el fichero empieza por la línea de cabecera <c>* norma velocidad entero</c>.</summary>
        public bool HasHeader;
        /// <summary>Texto de la línea de cabecera tal cual (aunque no se haya podido interpretar).</summary>
        public string HeaderRaw;
        /// <summary>Fichero de instrucción de carreteras (norma) de la cabecera; null si no hay cabecera o no se pudo interpretar.</summary>
        public string Norm;
        /// <summary>Velocidad de proyecto de la cabecera (km/h).</summary>
        public double Speed;
        /// <summary>Tercer campo de la cabecera (un entero, 0 en todos los ejemplos); su significado no consta y se conserva como texto.</summary>
        public string Extra = "0";
        public readonly List<EjeElement> Elements = new List<EjeElement>();
        /// <summary>Alineaciones conservadas tras los elementos (vacío si el eje no las conserva).</summary>
        public readonly List<EjeAlignment> Alignments = new List<EjeAlignment>();
        /// <summary>Líneas no reconocidas entre los elementos; su posición es el número de elementos que las preceden.</summary>
        public readonly List<RoadRawLine> RawLines = new List<RoadRawLine>();
        public readonly List<RoadIssue> Issues = new List<RoadIssue>();
    }

    /// <summary>Lectura y escritura de ficheros de eje en planta .EJE de el programa de referencia (spec 020).</summary>
    public static class EjeFile
    {
        public static EjeDocument Read(string path)
        {
            return Parse(RoadText.ReadAllText(path), path);
        }

        public static EjeDocument Parse(string text, string fileName)
        {
            var doc = new EjeDocument { FileName = fileName };
            var lines = RoadText.SplitLines(text);
            RoadText.RequireLines(lines, fileName);
            bool started = false; // ya hay una línea que no es en blanco
            for (int i = 0; i < lines.Count; i++)
            {
                int ln = i + 1;
                string line = lines[i];
                if (line.Trim().Length == 0) continue;
                bool first = !started;
                started = true;

                if (first && line[0] == '*')
                {
                    ParseHeader(doc, line, fileName, ln);
                    continue;
                }
                if (line.IndexOf('\t') >= 0)
                {
                    doc.Alignments.Add(ParseAlignmentLine(line, ln));
                    continue;
                }
                string[] t = RoadText.Tokenize(line);
                if (t.Length != 6)
                {
                    doc.Issues.Add(new RoadIssue(fileName, ln, "línea no reconocida (" + t.Length + " campos en lugar de 6); se conserva sin interpretar"));
                    doc.RawLines.Add(new RoadRawLine { Position = doc.Elements.Count, Text = line });
                    continue;
                }
                doc.Elements.Add(new EjeElement
                {
                    Pk = RoadText.ParseNumber(t[0], fileName, ln, "PK"),
                    X = RoadText.ParseNumber(t[1], fileName, ln, "X"),
                    Y = RoadText.ParseNumber(t[2], fileName, ln, "Y"),
                    Azimuth = RoadText.ParseNumber(t[3], fileName, ln, "azimut"),
                    ClothoidParameter = RoadText.ParseNumber(t[4], fileName, ln, "parámetro de clotoide"),
                    Radius = RoadText.ParseNumber(t[5], fileName, ln, "radio"),
                    Line = ln
                });
            }
            if (doc.Elements.Count == 0) throw new RoadFormatException(fileName, 0, "el fichero no contiene elementos");
            return doc;
        }

        /// <summary>
        /// Texto con el formato que escribe el programa de referencia: cabecera opcional <c>* norma %8.3f entero</c> y una línea en blanco, los elementos
        /// con <c>%15.8f%21.8f%21.8f%16.8f%16.8f%16.8f</c>, y, si hay alineaciones, dos líneas en blanco y una línea por alineación;
        /// CRLF y salto de línea final.
        /// </summary>
        /// <exception cref="ArgumentException">Modelo incoherente: sin elementos, PK que decrecen (los repetidos valen), valores no
        /// finitos, cabecera no válida o líneas con saltos de línea. La geometría no se valida.</exception>
        public static string ToText(EjeDocument doc)
        {
            Validate(doc);
            var sb = new StringBuilder();
            if (doc.HasHeader)
            {
                if (doc.Norm != null)
                    sb.Append("* ").Append(doc.Norm).Append(' ').Append(RoadText.FormatFixed(doc.Speed, 8, 3)).Append(' ').Append(doc.Extra);
                else
                    sb.Append(doc.HeaderRaw);
                sb.Append("\r\n\r\n");
            }
            RoadText.AppendRecords(sb, doc.Elements.Count, doc.RawLines, i =>
            {
                var e = doc.Elements[i];
                return RoadText.FormatFixed(e.Pk, 15, 8) + RoadText.FormatFixed(e.X, 21, 8) + RoadText.FormatFixed(e.Y, 21, 8)
                    + RoadText.FormatFixed(e.Azimuth, 16, 8) + RoadText.FormatFixed(e.ClothoidParameter, 16, 8) + RoadText.FormatFixed(e.Radius, 16, 8);
            });
            if (doc.Alignments.Count > 0)
            {
                sb.Append("\r\n\r\n");
                foreach (var a in doc.Alignments) sb.Append(a.RawLine).Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Escribe el fichero (atómico; no sobrescribe un fichero existente salvo que se pida).</summary>
        public static void Write(EjeDocument doc, string path, bool overwrite)
        {
            RoadText.WriteNew(path, ToText(doc), overwrite);
        }

        static void Validate(EjeDocument doc)
        {
            if (doc.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            if (doc.HasHeader)
            {
                if (doc.Norm != null)
                {
                    if (doc.Norm.Length == 0 || doc.Norm.IndexOfAny(new[] { ' ', '\t', '\r', '\n' }) >= 0)
                        throw new ArgumentException("la norma de la cabecera no es válida (sin espacios ni vacía): '" + doc.Norm + "'");
                    if (double.IsNaN(doc.Speed) || double.IsInfinity(doc.Speed)) throw new ArgumentException("valor no finito en la velocidad de la cabecera");
                    int ignored;
                    if (!int.TryParse(doc.Extra, NumberStyles.Integer, CultureInfo.InvariantCulture, out ignored))
                        throw new ArgumentException("el tercer campo de la cabecera debe ser un entero: '" + doc.Extra + "'");
                }
                else if (doc.HeaderRaw == null || doc.HeaderRaw.Length == 0 || doc.HeaderRaw[0] != '*' || doc.HeaderRaw.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                    throw new ArgumentException("cabecera no válida (debe empezar por * y no tener saltos de línea): '" + doc.HeaderRaw + "'");
            }
            for (int i = 0; i < doc.Elements.Count; i++)
            {
                var e = doc.Elements[i];
                string at = " en el elemento " + (i + 1);
                CheckEjeFinite(e.Pk, "PK", at); CheckEjeFinite(e.X, "X", at); CheckEjeFinite(e.Y, "Y", at);
                CheckEjeFinite(e.Azimuth, "azimut", at); CheckEjeFinite(e.ClothoidParameter, "parámetro de clotoide", at); CheckEjeFinite(e.Radius, "radio", at);
                if (i > 0 && e.Pk < doc.Elements[i - 1].Pk)
                    throw new ArgumentException("el PK decrece" + at + " (" + e.Pk.ToString("R", CultureInfo.InvariantCulture) + " tras "
                        + doc.Elements[i - 1].Pk.ToString("R", CultureInfo.InvariantCulture) + ")");
            }
            foreach (var a in doc.Alignments)
                if (a.RawLine == null || a.RawLine.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                    throw new ArgumentException("línea de alineación no válida (vacía o con saltos de línea)");
        }

        static void CheckEjeFinite(double x, string field, string at)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) throw new ArgumentException("valor no finito en " + field + at);
        }

        static void ParseHeader(EjeDocument doc, string line, string fileName, int ln)
        {
            doc.HasHeader = true;
            doc.HeaderRaw = line;
            string[] t = RoadText.Tokenize(line.Substring(1));
            double speed;
            if (t.Length == 3 && RoadText.TryParseNumber(t[1], out speed))
            {
                doc.Norm = t[0]; doc.Speed = speed; doc.Extra = t[2];
            }
            else
                doc.Issues.Add(new RoadIssue(fileName, ln, "cabecera no reconocida (se esperaba «* norma velocidad entero»); se conserva sin interpretar"));
        }

        /// <summary>En esta etapa las alineaciones se conservan sin interpretar (texto original y código).</summary>
        static EjeAlignment ParseAlignmentLine(string line, int ln)
        {
            var a = new EjeAlignment { RawLine = line, Line = ln };
            string code = line.Split('\t')[0].Trim();
            int c;
            if (int.TryParse(code, NumberStyles.Integer, CultureInfo.InvariantCulture, out c)) a.Code = c;
            return a;
        }
    }
}
