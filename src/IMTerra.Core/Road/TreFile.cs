using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Lectura y escritura de ficheros de perfiles transversales esviados .TRE de el programa de referencia (spec 037a, RF-1; <c>Funciones_probadas.md</c> §48.1).
    /// Formato: por cada corte una línea <c>n,esviaje</c> (n vértices; esviaje en grados centesimales con tres decimales) y n líneas de
    /// vértice como las del .TRA (<c>%8.3f%9.3f%9.3f</c> y el código); ASCII Latin-1, CRLF y, a diferencia del .TRA, sin cabecera <c>*ruta</c>.
    /// Cada cabecera abre un corte propio: puede haber varios cortes con el mismo PK y distinto esviaje, y los PK no tienen que crecer.
    /// </summary>
    public static class TreFile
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
            TraProfile current = null;
            int declared = 0, headerLine = 0, points = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                int ln = i + 1;
                string line = lines[i];
                if (line.Trim().Length == 0) continue;
                if (line[0] == '*')
                {
                    if (current == null) { doc.HeaderLines.Add(line); continue; }
                    doc.Issues.Add(new RoadIssue(fileName, ln, "línea marcada con * tras los datos; se conserva sin interpretar"));
                    doc.RawLines.Add(new RoadRawLine { Position = points, Text = line });
                    continue;
                }
                if (line.IndexOf(',') >= 0)
                {
                    CloseCut(doc, current, declared, headerLine, fileName);
                    string[] h = line.Split(',');
                    if (h.Length != 2) throw new RoadFormatException(fileName, ln, "cabecera de corte no válida (se esperaba «n,esviaje»)");
                    double n = RoadText.ParseNumber(h[0].Trim(), fileName, ln, "número de vértices");
                    double skew = RoadText.ParseNumber(h[1].Trim(), fileName, ln, "esviaje");
                    if (n < 0 || n != Math.Floor(n)) throw new RoadFormatException(fileName, ln, "número de vértices no válido: " + h[0].Trim());
                    declared = (int)n; headerLine = ln;
                    current = new TraProfile { Skew = skew };
                    doc.Profiles.Add(current);
                    continue;
                }
                if (current == null) throw new RoadFormatException(fileName, ln, "vértice antes de la cabecera del corte («n,esviaje»)");
                string[] t; int end;
                if (!RoadText.ScanTokens(line, 3, out t, out end))
                    throw new RoadFormatException(fileName, ln, "vértice incompleto (se esperaban PK, distancia y cota)");
                double pk = RoadText.ParseNumber(t[0], fileName, ln, "PK");
                var p = new TraPoint
                {
                    Offset = RoadText.ParseNumber(t[1], fileName, ln, "desplazamiento"),
                    Elevation = RoadText.ParseNumber(t[2], fileName, ln, "cota"),
                    Line = ln
                };
                string rest = line.Substring(end);
                p.Layer = rest.Length == 0 ? null : rest.Substring(1);
                if (current.Points.Count == 0) current.Pk = pk;
                else if (pk != current.Pk) doc.Issues.Add(new RoadIssue(fileName, ln, "el PK del vértice (" + t[0] + ") no coincide con el del corte; se usa el del primer vértice"));
                current.Points.Add(p);
                points++;
            }
            CloseCut(doc, current, declared, headerLine, fileName);
            if (points == 0) throw new RoadFormatException(fileName, 0, "el fichero no contiene vértices");
            return doc;
        }

        static void CloseCut(TraDocument doc, TraProfile cut, int declared, int headerLine, string fileName)
        {
            if (cut == null) return;
            if (cut.Points.Count == 0) throw new RoadFormatException(fileName, headerLine, "corte sin vértices");
            if (cut.Points.Count != declared)
                doc.Issues.Add(new RoadIssue(fileName, headerLine, "la cabecera declara " + declared + " vértices y el corte tiene " + cut.Points.Count + "; se usan los leídos"));
        }

        /// <summary>
        /// Texto con el formato de el programa de referencia: por cada corte <c>n,esviaje</c> (tres decimales) y sus vértices; las líneas de cabecera <c>*</c> del
        /// modelo, si las hay, van delante.
        /// </summary>
        /// <exception cref="ArgumentException">Modelo incoherente: sin cortes, cortes sin vértices, esviaje no finito o fuera de −100 a 100,
        /// valores no finitos o textos con saltos de línea.</exception>
        public static string ToText(TraDocument doc)
        {
            Validate(doc);
            var sb = new StringBuilder();
            foreach (string h in doc.HeaderLines) sb.Append(h).Append("\r\n");
            foreach (var pr in doc.Profiles)
            {
                sb.Append(pr.Points.Count.ToString(CultureInfo.InvariantCulture)).Append(',').Append(RoadText.FormatFixed(pr.Skew, 0, 3)).Append("\r\n");
                foreach (var p in pr.Points)
                {
                    sb.Append(RoadText.FormatFixed(pr.Pk, 8, 3)).Append(RoadText.FormatFixed(p.Offset, 9, 3)).Append(RoadText.FormatFixed(p.Elevation, 9, 3));
                    if (p.Layer != null) sb.Append(' ').Append(p.Layer);
                    sb.Append("\r\n");
                }
            }
            return sb.ToString();
        }

        /// <summary>Escribe el fichero (atómico; no sobrescribe un fichero existente salvo que se pida).</summary>
        public static void Write(TraDocument doc, string path, bool overwrite)
        {
            RoadText.WriteNew(path, ToText(doc), overwrite);
        }

        static void Validate(TraDocument doc)
        {
            if (doc == null || doc.Profiles.Count == 0) throw new ArgumentException("el modelo no tiene cortes");
            foreach (string h in doc.HeaderLines)
                if (h == null || h.Length == 0 || h[0] != '*' || h.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                    throw new ArgumentException("línea de cabecera no válida (debe empezar por * y no tener saltos de línea): '" + h + "'");
            for (int i = 0; i < doc.Profiles.Count; i++)
            {
                var pr = doc.Profiles[i];
                string at = " en el corte " + (i + 1);
                if (double.IsNaN(pr.Pk) || double.IsInfinity(pr.Pk)) throw new ArgumentException("valor no finito en PK" + at);
                if (double.IsNaN(pr.Skew) || double.IsInfinity(pr.Skew)) throw new ArgumentException("valor no finito en el esviaje" + at);
                if (pr.Skew < -100 || pr.Skew > 100) throw new ArgumentException("esviaje fuera de −100 a 100" + at);
                if (pr.Points.Count == 0) throw new ArgumentException("el corte " + (i + 1) + " está sin vértices");
                for (int j = 0; j < pr.Points.Count; j++)
                {
                    var p = pr.Points[j];
                    string pat = " en el vértice " + (j + 1) + " del corte " + (i + 1);
                    if (double.IsNaN(p.Offset) || double.IsInfinity(p.Offset)) throw new ArgumentException("valor no finito en la distancia" + pat);
                    if (double.IsNaN(p.Elevation) || double.IsInfinity(p.Elevation)) throw new ArgumentException("valor no finito en la cota" + pat);
                    if (p.Layer != null && p.Layer.IndexOfAny(new[] { '\r', '\n' }) >= 0) throw new ArgumentException("el código no puede contener saltos de línea" + pat);
                    if (j > 0 && p.Offset < pr.Points[j - 1].Offset)
                        throw new ArgumentException("la distancia decrece" + pat + " (" + p.Offset.ToString("R", CultureInfo.InvariantCulture)
                            + " tras " + pr.Points[j - 1].Offset.ToString("R", CultureInfo.InvariantCulture) + ")");
                }
            }
        }
    }
}
