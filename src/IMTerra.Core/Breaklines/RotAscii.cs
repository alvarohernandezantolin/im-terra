using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Formato ASCII de líneas de rotura (spec 051 RF-15 y RF-19), el de <i>Exportar ▸ ASCII</i> de el programa de referencia: por capa <c>capa color tipo 0 0</c> y una línea en
    /// blanco; por polilínea <c>capa 256 tipo 0 0</c>, una línea en blanco, los vértices <c>X Y [Z] </c> y una línea en blanco. Lleva coordenadas, no
    /// números de punto.
    /// </summary>
    public static class RotAscii
    {
        // ------------------------------------------------------------------ escribir

        /// <summary>
        /// Escribe las polilíneas por capas en orden alfabético y sin las vacías. Las 3D llevan siempre Z (el programa de referencia la pierde si es constante, D-4) y las 2D
        /// nunca; la cerrada repite el primer vértice; un arco pone su «bulge» tras la Z del primer vértice del tramo (en las 2D, con Z 0).
        /// </summary>
        public static string Write(IList<RotLayer> layers, IEnumerable<RotLine> lines)
        {
            var byLayer = new Dictionary<string, List<RotLine>>(StringComparer.OrdinalIgnoreCase);
            foreach (var l in lines)
            {
                if (l.Pts.Count < 2) continue;
                List<RotLine> list;
                if (!byLayer.TryGetValue(l.Layer ?? "", out list)) byLayer[l.Layer ?? ""] = list = new List<RotLine>();
                list.Add(l);
            }
            var sb = new StringBuilder();
            foreach (string key in byLayer.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                var layer = layers == null ? null : layers.FirstOrDefault(l => string.Equals(l.Name, key, StringComparison.OrdinalIgnoreCase));
                string name = layer != null ? layer.Name : key;
                string type = RotText.Linetype(layer).ToUpperInvariant();
                sb.Append(name).Append(' ').Append(layer == null ? 7 : layer.Color).Append(' ').Append(type).Append(" 0 0\r\n\r\n");
                foreach (var l in byLayer[key])
                {
                    sb.Append(name).Append(' ').Append(l.Color).Append(' ').Append(type).Append(" 0 0\r\n\r\n");
                    int n = l.Pts.Count;
                    for (int i = 0; i < n; i++) Vertex(sb, l, l.Pts[i], l.BulgeAt(i));
                    if (l.Closed) Vertex(sb, l, l.Pts[0], 0);
                    sb.Append("\r\n");
                }
            }
            return sb.ToString();
        }

        static void Vertex(StringBuilder sb, RotLine line, XYZ p, double bulge)
        {
            sb.Append(RotText.Num(p.X, 6)).Append(' ').Append(RotText.Num(p.Y, 6)).Append(' ');
            bool arc = Math.Abs(bulge) > 1e-12;
            if (line.Is3D) sb.Append(RotText.Num(p.Z, 6)).Append(' ');
            else if (arc) sb.Append(RotText.Num(0, 6)).Append(' ');
            if (arc) sb.Append(RotText.Num(bulge, 15)).Append(' ');
            sb.Append("\r\n");
        }

        // ------------------------------------------------------------------ leer

        /// <summary>
        /// Lee un fichero ASCII. Una cabecera de cinco elementos seguida de otra define la capa; seguida de vértices es una polilínea. La polilínea es 3D si
        /// algún vértice tiene exactamente tres valores (<c>X Y Z</c>) y 2D a cota 0 si no; un cuarto valor es el «bulge» del tramo; el primer vértice
        /// repetido al final la cierra.
        /// </summary>
        public static RotFile Read(string text)
        {
            var file = new RotFile();
            string[] header = null;       // cabecera pendiente
            int headerLine = 0;
            RotLine cur = null;
            bool any3D = false;
            Action finish = () =>
            {
                if (cur == null) return;
                if (cur.Pts.Count >= 2)
                {
                    cur.Is3D = any3D;
                    if (!any3D) for (int i = 0; i < cur.Pts.Count; i++) { var p = cur.Pts[i]; cur.Pts[i] = new XYZ(p.X, p.Y, 0); }
                    int last = cur.Pts.Count - 1;
                    if (last >= 2 && Math.Abs(cur.Pts[0].X - cur.Pts[last].X) < 5e-7 && Math.Abs(cur.Pts[0].Y - cur.Pts[last].Y) < 5e-7
                        && (!cur.Is3D || Math.Abs(cur.Pts[0].Z - cur.Pts[last].Z) < 5e-7))
                    {
                        cur.Closed = true;
                        cur.Pts.RemoveAt(last);
                        cur.Bulges.RemoveAt(last);
                    }
                    file.Lines.Add(cur);
                }
                cur = null;
                any3D = false;
            };
            Action<string[]> define = h =>
            {
                // cabecera de capa: la primera vez que se ve el nombre
                if (file.FindLayer(h[0]) == null) file.Layers.Add(new RotLayer { Name = h[0], Color = ColorOf(h[1]), Linetype = h[2] });
            };

            int lineNo = 0;
            foreach (string raw in RotText.Lines(text))
            {
                lineNo++;
                string s = raw.Trim();
                if (s.Length == 0) { finish(); continue; }
                string[] w = RotText.Words(s);
                if (w.Length >= 5)
                {
                    int color, a, b;
                    if (!RotText.TryInt(w[w.Length - 4], out color) || !RotText.TryInt(w[w.Length - 2], out a) || !RotText.TryInt(w[w.Length - 1], out b))
                    { file.Warnings.Add("Cabecera sin sentido en la línea " + lineNo + ": «" + s + "»."); continue; }
                    finish();
                    // una cabecera sin vértices detrás define la capa
                    if (header != null) define(header);
                    string name = string.Join(" ", w.Take(w.Length - 4));
                    header = new[] { name, w[w.Length - 4], w[w.Length - 3] };
                    headerLine = lineNo;
                    continue;
                }
                double x, y, z = 0, bulge = 0;
                bool ok = w.Length >= 2 && w.Length <= 4 && RotText.TryNum(w[0], out x) && RotText.TryNum(w[1], out y)
                          && (w.Length < 3 || RotText.TryNum(w[2], out z)) && (w.Length < 4 || RotText.TryNum(w[3], out bulge));
                if (!ok) { file.Warnings.Add("No se entiende la línea " + lineNo + ": «" + s + "»."); continue; }
                RotText.TryNum(w[0], out x); RotText.TryNum(w[1], out y);
                if (cur == null)
                {
                    if (header == null) { file.Warnings.Add("Falta la cabecera de la polilínea antes de la línea " + lineNo + "."); continue; }
                    int color = ColorOf(header[1]);
                    if (file.FindLayer(header[0]) == null) file.Layers.Add(new RotLayer { Name = header[0], Color = color == 256 ? 7 : color, Linetype = header[2] });
                    cur = new RotLine { Layer = header[0], Color = color };
                    header = null;
                }
                if (w.Length == 3) any3D = true;
                cur.Add(new XYZ(x, y, z), bulge);
            }
            finish();
            if (header != null) define(header);
            return file;
        }

        static int ColorOf(string s)
        {
            int c;
            return RotText.TryInt(s, out c) && c >= 0 && c <= 256 ? c : 7;
        }
    }
}
