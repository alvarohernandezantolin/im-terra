using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>El texto <c>.ROT</c> de el programa de referencia y lo que no se pudo escribir.</summary>
    public sealed class RotNumberedWrite
    {
        public string Text = "";
        public int Written;
        /// <summary>Polilíneas que no se escribieron: algún vértice no coincide con un punto, o el nombre del punto no cabe en el formato.</summary>
        public List<RotLine> OmittedLines = new List<RotLine>();
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Formato ref de líneas de rotura (<c>.ROT</c>, spec 051 RF-13, RF-14 y RF-18): <c>capa color tipo</c> y, por polilínea, los números de punto
    /// separados por «, » (<c>, C</c> si es cerrada, <c>:ARC inicio fin bulge</c> para un arco) y una línea en blanco. Observado con el programa de referencia (§67).
    /// </summary>
    public static class RotNumbered
    {
        const string CrLf = "\r\n";

        // ------------------------------------------------------------------ escribir

        /// <summary>
        /// Escribe las polilíneas con los nombres de los puntos que coinciden con sus vértices <b>por X e Y</b>. Las capas salen por orden alfabético y sin las
        /// vacías; las polilíneas, en el orden dado. Un punto que cae sobre un tramo recto se incorpora a la línea.
        /// </summary>
        public static RotNumberedWrite Write(IList<RotLayer> layers, IEnumerable<RotLine> lines, IList<PointRecord> points, double tolerance)
        {
            var res = new RotNumberedWrite();
            var match = new RotPointMatch(points, tolerance);
            var byLayer = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var repeated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var line in lines)
            {
                string text = Encode(line, match, res, repeated);
                if (text == null) { res.OmittedLines.Add(line); continue; }
                List<string> list;
                if (!byLayer.TryGetValue(line.Layer ?? "", out list)) { byLayer[line.Layer ?? ""] = list = new List<string>(); names[line.Layer ?? ""] = line.Layer ?? ""; }
                list.Add(text);
                res.Written++;
            }

            var sb = new StringBuilder();
            foreach (string key in byLayer.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                var layer = layers == null ? null : layers.FirstOrDefault(l => string.Equals(l.Name, key, StringComparison.OrdinalIgnoreCase));
                sb.Append(layer != null ? layer.Name : key).Append(' ').Append(layer == null ? 7 : layer.Color).Append(' ').Append(RotText.Linetype(layer)).Append("\r\n");
                foreach (string text in byLayer[key]) sb.Append(text).Append("\r\n\r\n");
            }
            res.Text = sb.ToString();
            return res;
        }

        static string Name(PointRecord p) { return (p.Name ?? "").Trim(); }

        /// <summary>El texto de una polilínea o null si no se puede escribir.</summary>
        static string Encode(RotLine line, RotPointMatch match, RotNumberedWrite res, HashSet<string> repeated)
        {
            int n = line.Pts.Count;
            if (n < 2) return null;
            var pts = new List<PointRecord>(n);
            for (int i = 0; i < n; i++)
            {
                int others;
                var p = match.Find(line.Pts[i].X, line.Pts[i].Y, out others);
                if (p == null || Name(p).Length == 0) return null;
                if (Name(p).IndexOf(',') >= 0 || Name(p).IndexOfAny(new[] { ' ', '\t' }) >= 0)
                {
                    res.Warnings.Add("El punto '" + Name(p) + "' tiene una coma o un espacio en el nombre y no cabe en el formato ref: la polilínea de la capa " + line.Layer + " no se escribe.");
                    return null;
                }
                if (others > 0 && repeated.Add(Name(p))) res.Warnings.Add("Hay más de un punto en la posición del '" + Name(p) + "'; se toma el primero.");
                pts.Add(p);
            }

            int segments = line.Closed ? n : n - 1;
            // las líneas que se escriben: listas de nombres y marcas de arco
            var output = new List<string>();
            var current = new List<string> { Name(pts[0]) };
            bool arcEnd = false, closingArc = false;
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % n;
                double bulge = line.BulgeAt(i);
                if (Math.Abs(bulge) > 1e-12)
                {
                    // la lista que llega hasta el principio del arco (si solo es ese punto, no se escribe)
                    if (current.Count >= 2) output.Add(string.Join(", ", current));
                    current.Clear();
                    output.Add(":ARC " + Name(pts[i]) + " " + Name(pts[j]) + " " + RotText.Num(bulge, 15));
                    if (j == 0) closingArc = true; else current.Add(Name(pts[j]));
                    arcEnd = true;
                    continue;
                }
                arcEnd = false;
                foreach (var inside in match.OnSegment(line.Pts[i], line.Pts[j])) current.Add(Name(inside));
                if (j != 0) current.Add(Name(pts[j]));
            }
            // una continuación que solo repite el final del arco no se escribe
            if (current.Count == 1 && arcEnd) current.Clear();
            if (line.Closed)
            {
                if (closingArc) { if (current.Count > 0) output.Add(string.Join(", ", current)); current.Clear(); output.Add("C"); }
                else current.Add("C");
            }
            if (current.Count > 0) output.Add(string.Join(", ", current));
            return string.Join(CrLf, output);
        }

        // ------------------------------------------------------------------ leer

        /// <summary>
        /// Lee un <c>.ROT</c>. Una línea de tres elementos con un entero de color es la cabecera de una capa, tres nombres separados por espacios son un
        /// intervalo (<c>inicial final incremento</c>), una lista separada por comas son nombres de punto, <c>C</c> al final (o suelta) cierra y una línea en
        /// blanco acaba la polilínea. Lo que no se entiende se anota en <see cref="RotFile.Warnings"/> con su número de línea.
        /// </summary>
        public static RotFile Read(string text, IList<PointRecord> points)
        {
            var file = new RotFile();
            var byName = new Dictionary<string, PointRecord>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in points) { string n = Name(p); if (n.Length > 0 && !byName.ContainsKey(n)) byName[n] = p; }

            RotLayer layer = null;
            RotLine cur = null;
            int lineNo = 0;
            Action finish = () =>
            {
                if (cur == null) return;
                if (cur.Pts.Count >= 2) file.Lines.Add(cur);
                else file.Warnings.Add("Una polilínea de la capa " + cur.Layer + " tiene un solo vértice (hasta la línea " + (lineNo - 1) + "): no se dibuja.");
                cur = null;
            };
            foreach (string raw in RotText.Lines(text))
            {
                lineNo++;
                string s = raw.Trim();
                if (s.Length == 0) { finish(); continue; }
                string[] words = RotText.Words(s);

                bool hasComma = s.IndexOf(',') >= 0;
                if (!hasComma && words.Length == 3 && !s.StartsWith(":", StringComparison.Ordinal))
                {
                    int color, step;
                    bool interval = RotText.TryInt(words[2], out step) && EndsWithDigit(words[0]) && EndsWithDigit(words[1]);
                    if (!interval && RotText.TryInt(words[1], out color))
                    {
                        finish();
                        if (color < 0 || color > 256) { file.Warnings.Add("Color " + color + " fuera de 0 a 256 en la línea " + lineNo + "; se usa el 7."); color = 7; }
                        layer = file.FindLayer(words[0]);
                        if (layer == null) { layer = new RotLayer { Name = words[0], Color = color, Linetype = words[2] }; file.Layers.Add(layer); }
                        else { layer.Color = color; layer.Linetype = words[2]; }
                        continue;
                    }
                    if (interval)
                    {
                        if (!RequireLayer(layer, file, lineNo)) continue;
                        var seq = PointSequence.Interval(points, words[0], words[1], step);
                        if (seq.Error != null) { file.Warnings.Add(seq.Error + " (línea " + lineNo + ")"); continue; }
                        if (cur == null) cur = NewLine(layer);
                        foreach (var p in seq.Points) AppendVertex(cur, p);
                        continue;
                    }
                }

                if (!RequireLayer(layer, file, lineNo)) continue;

                if (s.StartsWith(":ARC", StringComparison.OrdinalIgnoreCase))
                {
                    double bulge;
                    if (words.Length != 4 || !RotText.TryNum(words[3], out bulge)) { file.Warnings.Add("Arco mal escrito en la línea " + lineNo + ": «" + s + "»."); continue; }
                    PointRecord a, b;
                    if (!byName.TryGetValue(words[1], out a)) { file.Warnings.Add("Punto '" + words[1] + "' inexistente en línea " + lineNo); continue; }
                    if (!byName.TryGetValue(words[2], out b)) { file.Warnings.Add("Punto '" + words[2] + "' inexistente en línea " + lineNo); continue; }
                    if (cur == null) cur = NewLine(layer);
                    var va = PointSequence.Vertex(a);
                    if (cur.Pts.Count == 0 || !SameXY(cur.Pts[cur.Pts.Count - 1], va)) cur.Add(va, bulge);
                    else cur.Bulges[cur.Pts.Count - 1] = bulge;
                    cur.Add(PointSequence.Vertex(b));
                    continue;
                }

                // una lista: nombres separados por comas (o por espacios), con una «C» al final que cierra
                var items = hasComma ? s.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList() : words.ToList();
                bool close = false;
                if (items.Count > 0 && string.Equals(items[items.Count - 1], "C", StringComparison.OrdinalIgnoreCase)) { close = true; items.RemoveAt(items.Count - 1); }
                if (cur == null && items.Count > 0) cur = NewLine(layer);
                foreach (string name in items)
                {
                    PointRecord p;
                    if (!byName.TryGetValue(name, out p)) { file.Warnings.Add("Punto '" + name + "' inexistente en línea " + lineNo); continue; }
                    AppendVertex(cur, p);
                }
                if (close)
                {
                    if (cur == null) { file.Warnings.Add("La «C» de la línea " + lineNo + " no cierra ninguna polilínea."); continue; }
                    cur.Closed = true;
                    // un arco de cierre deja el primer vértice repetido al final
                    if (cur.Pts.Count > 2 && SameXY(cur.Pts[0], cur.Pts[cur.Pts.Count - 1]))
                    {
                        cur.Pts.RemoveAt(cur.Pts.Count - 1);
                        if (cur.Bulges.Count > cur.Pts.Count) cur.Bulges.RemoveAt(cur.Bulges.Count - 1);
                    }
                }
            }
            finish();
            return file;
        }

        static bool RequireLayer(RotLayer layer, RotFile file, int lineNo)
        {
            if (layer != null) return true;
            file.Warnings.Add("Falta la cabecera de capa («capa color tipo») antes de la línea " + lineNo + ".");
            return false;
        }

        static RotLine NewLine(RotLayer layer) { return new RotLine { Layer = layer.Name, Color = layer.Color, Is3D = true }; }

        static void AppendVertex(RotLine line, PointRecord p)
        {
            var v = PointSequence.Vertex(p);
            if (line.Pts.Count > 0 && SameXY(line.Pts[line.Pts.Count - 1], v)) return;
            line.Add(v);
        }

        static bool SameXY(XYZ a, XYZ b) { return Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9; }

        static bool EndsWithDigit(string s) { return s.Length > 0 && s[s.Length - 1] >= '0' && s[s.Length - 1] <= '9'; }
    }
}
