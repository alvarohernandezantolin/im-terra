using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Elemento de la librería: un nombre y sus piezas (rectas, curvas y clotoides; solo la forma, sin posición).</summary>
    public sealed class TraceLibraryItem
    {
        public string Name;
        public readonly List<TraceElement> Pieces = new List<TraceElement>();
    }

    /// <summary>Categoría de la librería.</summary>
    public sealed class TraceLibraryCategory
    {
        public string Name;
        public readonly List<TraceLibraryItem> Items = new List<TraceLibraryItem>();
    }

    /// <summary>
    /// Librería de Alineaciones (spec 058, RF-4) con el formato de <c>libAlin.ini</c> de el programa de referencia (§74.2): una sección <c>[categoría]</c>, cada
    /// elemento con <c>* nombre</c> y una línea por pieza tras un tabulador: recta <c>0, L</c>; curva <c>1, R, L</c> con R + a izquierdas (al revés
    /// que IM-Terra); clotoide <c>2, Re, Rs, A</c> con los signos de IM-Terra (+ a derechas). Seis decimales y «, » como separador; los elementos
    /// van ordenados por nombre y cada categoría acaba con una línea en blanco.
    /// </summary>
    public sealed class TraceLibrary
    {
        /// <summary>Máximo de piezas de un elemento (P-5): «Demasiados elementos».</summary>
        public const int MaxPieces = 100;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public readonly List<TraceLibraryCategory> Categories = new List<TraceLibraryCategory>();

        static string N(double v) { return (v == 0 ? 0.0 : v).ToString("0.000000", Inv); }

        /// <summary>Comprueba un nombre [MSG 21,6].</summary>
        public static void CheckName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new TraceException("Escriba un nombre");
            if (name.IndexOfAny(new[] { '[', ']', '*' }) >= 0) throw new TraceException("No estan permitidos los caracteres '[', ']', y '*'");
            if (name.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0) throw new TraceException("El nombre no puede tener saltos de línea ni tabuladores");
        }

        public TraceLibraryCategory Category(string name)
        {
            return Categories.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        public TraceLibraryCategory AddCategory(string name)
        {
            name = (name ?? "").Trim();
            CheckName(name);
            if (Category(name) != null) throw new TraceException("Ya existe una categoria con ese nombre");
            var c = new TraceLibraryCategory { Name = name };
            Categories.Add(c);
            return c;
        }

        public void RemoveCategory(string name)
        {
            var c = Category(name);
            if (c != null) Categories.Remove(c);
        }

        /// <summary>Añade un elemento con las piezas dadas (se copian sin posición ni PK), en orden alfabético.</summary>
        public TraceLibraryItem AddItem(string category, string name, IList<TraceElement> pieces)
        {
            var c = Category(category);
            if (c == null) throw new TraceException("Elija una categoría");
            name = (name ?? "").Trim();
            CheckName(name);
            if (c.Items.Any(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase))) throw new TraceException("Ya existe un elemento con ese nombre");
            if (pieces == null || pieces.Count == 0) throw new TraceException("Seleccione antes al menos un elemento de trazado");
            if (pieces.Count > MaxPieces) throw new TraceException("Demasiados elementos");
            var it = new TraceLibraryItem { Name = name };
            foreach (var p in pieces) { var q = p.Clone(); q.X = q.Y = q.Azimuth = q.Pk = 0; it.Pieces.Add(q); }
            c.Items.Add(it);
            Sort(c);
            return it;
        }

        static void Sort(TraceLibraryCategory c)
        {
            var sorted = c.Items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
            c.Items.Clear(); c.Items.AddRange(sorted);
        }

        public void RemoveItem(string category, string name)
        {
            var c = Category(category);
            if (c == null) return;
            c.Items.RemoveAll(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Texto del fichero (CRLF), como lo escribe el programa de referencia.</summary>
        public string ToText()
        {
            var sb = new StringBuilder();
            foreach (var c in Categories)
            {
                sb.Append('[').Append(c.Name).Append("]\r\n");
                foreach (var it in c.Items)
                {
                    sb.Append("* ").Append(it.Name).Append("\r\n");
                    foreach (var p in it.Pieces)
                    {
                        sb.Append('\t');
                        if (p.Kind == TraceKind.Line) sb.Append("0, ").Append(N(p.Length));
                        else if (p.Kind == TraceKind.Arc) sb.Append("1, ").Append(N(-p.Radius)).Append(", ").Append(N(p.Length));
                        else sb.Append("2, ").Append(N(p.Re)).Append(", ").Append(N(p.Rs)).Append(", ").Append(N(p.A));
                        sb.Append("\r\n");
                    }
                }
                sb.Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Lee el texto de un <c>libAlin.ini</c>.</summary>
        /// <exception cref="FormatException">Una línea que no tiene el formato esperado (con su número).</exception>
        public static TraceLibrary Parse(string text)
        {
            var lib = new TraceLibrary();
            TraceLibraryCategory cat = null; TraceLibraryItem item = null;
            var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');
            for (int n = 0; n < lines.Length; n++)
            {
                string raw = lines[n].TrimEnd('\r'), line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    cat = new TraceLibraryCategory { Name = line.Substring(1, line.Length - 2) };
                    lib.Categories.Add(cat); item = null; continue;
                }
                if (line.StartsWith("*"))
                {
                    if (cat == null) throw new FormatException("línea " + (n + 1) + ": elemento fuera de una categoría");
                    item = new TraceLibraryItem { Name = line.Substring(1).Trim() };
                    cat.Items.Add(item); continue;
                }
                if (item == null) throw new FormatException("línea " + (n + 1) + ": pieza fuera de un elemento");
                var t = line.Split(',').Select(s => s.Trim()).ToArray();
                double[] v;
                try { v = t.Select(s => double.Parse(s, NumberStyles.Float, Inv)).ToArray(); }
                catch (FormatException) { throw new FormatException("línea " + (n + 1) + ": valor no numérico"); }
                int kind = (int)v[0];
                if (kind == 0 && v.Length >= 2) item.Pieces.Add(TraceElement.NewLine(0, 0, 0, v[1]));
                else if (kind == 1 && v.Length >= 3) item.Pieces.Add(TraceElement.NewArc(0, 0, 0, -v[1], v[2]));
                else if (kind == 2 && v.Length >= 4) item.Pieces.Add(TraceElement.NewClothoid(0, 0, 0, v[1], v[2], v[3]));
                else throw new FormatException("línea " + (n + 1) + ": pieza no válida");
            }
            return lib;
        }

        /// <summary>Lee el fichero (Latin-1, como los de el programa de referencia).</summary>
        public static TraceLibrary Read(string path) { return Parse(RoadText.Latin1.GetString(System.IO.File.ReadAllBytes(path))); }

        /// <summary>Escribe el fichero (Latin-1, CRLF) y deja antes una copia <c>.BAK</c> del anterior, como el programa de referencia.</summary>
        public void Write(string path)
        {
            if (System.IO.File.Exists(path)) System.IO.File.Copy(path, System.IO.Path.ChangeExtension(path, ".BAK"), true);
            RoadText.WriteNewBytes(path, RoadText.Latin1.GetBytes(ToText()), true);
        }

        /// <summary>
        /// Las piezas de un grupo para la librería: la cadena desde su inicio hasta el primer corte de continuidad (056-057), con las uniones que no
        /// cumplen en <paramref name="joints"/> (para el informe y la pregunta de el programa de referencia).
        /// </summary>
        public static List<TraceElement> PiecesOf(IList<TraceElement> group, out List<TraceJoint> joints)
        {
            joints = TraceGroup.Continuity(group);
            int end = joints.Count == 0 ? group.Count : joints[0].Index;
            return group.Take(end).Select(e => e.Clone()).ToList();
        }

        /// <summary>Dibuja las piezas encadenadas desde (x, y) con el azimut y el PK dados.</summary>
        public static List<TraceElement> Draw(IList<TraceElement> pieces, double x, double y, double azimuthGon, double pk)
        {
            var res = new List<TraceElement>();
            double az = azimuthGon;
            foreach (var p in pieces)
            {
                TraceElement e;
                if (p.Kind == TraceKind.Line) e = TraceElement.NewLine(x, y, az, p.Length);
                else if (p.Kind == TraceKind.Arc) e = TraceElement.NewArc(x, y, az, p.Radius, p.Length);
                else e = TraceElement.NewClothoid(x, y, az, p.Re, p.Rs, p.A);
                res.Add(e);
                e.EndPoint(out x, out y); az = e.EndAzimuth;
            }
            TraceFit.AssignPk(res, pk);
            return res;
        }
    }
}
