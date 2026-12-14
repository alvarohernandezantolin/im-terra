using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Tipo de primitiva del dibujo de transversales (spec 034b); <c>Hatch</c> es un relleno sólido de contorno cerrado (spec 042).</summary>
    public enum DrawKind { Line, Polyline, Text, Circle, Insert, Point, Hatch }

    /// <summary>
    /// Una primitiva del dibujo, independiente del CAD (spec 034b, plan: «primitivas en el núcleo»). Los puntos son:
    /// línea = 2 extremos; polilínea = vértices; texto = punto de inserción (10) y de alineación (11); círculo, inserción y punto = 1.
    /// </summary>
    public sealed class DrawPrim
    {
        public DrawKind Kind;
        public string Layer = "0";
        /// <summary>Color AutoCAD; 256 = por capa.</summary>
        public int Color = 256;
        public List<XYZ> Points = new List<XYZ>();
        public bool Closed;
        public string Text = "";
        public double Height, Rotation, Radius, ScaleX = 1, ScaleY = 1;
        /// <summary>Justificación horizontal y vertical del texto (códigos 72 y 73 de DXF).</summary>
        public int HJust, VJust;
        public string Style = "";
        public string BlockName = "";
        public List<KeyValuePair<string, string>> Attributes = new List<KeyValuePair<string, string>>();
        /// <summary>Número del perfil de la matriz al que pertenece (0 = general: título, escala…); sirve para vincular el dibujo y borrarlo por perfiles.</summary>
        public int ProfileNumber;

        public static DrawPrim Line(string layer, XYZ a, XYZ b, int color = 256)
        {
            var p = new DrawPrim { Kind = DrawKind.Line, Layer = layer, Color = color };
            p.Points.Add(a); p.Points.Add(b);
            return p;
        }

        public static DrawPrim Polyline(string layer, IEnumerable<XYZ> pts, bool closed = false, int color = 256)
        {
            var p = new DrawPrim { Kind = DrawKind.Polyline, Layer = layer, Color = color, Closed = closed };
            p.Points.AddRange(pts);
            return p;
        }

        public static DrawPrim TextAt(string layer, string text, XYZ insertion, XYZ alignment, double height, double rotation = 0, int hJust = 0, int vJust = 0, string style = "", int color = 256)
        {
            var p = new DrawPrim { Kind = DrawKind.Text, Layer = layer, Color = color, Text = text, Height = height, Rotation = rotation, HJust = hJust, VJust = vJust, Style = style };
            p.Points.Add(insertion); p.Points.Add(alignment);
            return p;
        }

        public static DrawPrim CircleAt(string layer, XYZ center, double radius, int color = 256)
        {
            var p = new DrawPrim { Kind = DrawKind.Circle, Layer = layer, Color = color, Radius = radius };
            p.Points.Add(center);
            return p;
        }

        public static DrawPrim PointAt(string layer, XYZ at, int color = 256)
        {
            var p = new DrawPrim { Kind = DrawKind.Point, Layer = layer, Color = color };
            p.Points.Add(at);
            return p;
        }

        public static DrawPrim InsertAt(string layer, string block, XYZ at, double sx = 1, double sy = 1, double rotation = 0, int color = 256)
        {
            var p = new DrawPrim { Kind = DrawKind.Insert, Layer = layer, Color = color, BlockName = block, ScaleX = sx, ScaleY = sy, Rotation = rotation };
            p.Points.Add(at);
            return p;
        }

        public DrawPrim Clone()
        {
            var c = (DrawPrim)MemberwiseClone();
            c.Points = new List<XYZ>(Points);
            c.Attributes = new List<KeyValuePair<string, string>>(Attributes);
            return c;
        }
    }

    /// <summary>Lista ordenada de primitivas con utilidades para compararla con un dibujo de referencia.</summary>
    public sealed class DrawPlan
    {
        public List<DrawPrim> Items = new List<DrawPrim>();
        /// <summary>Definiciones de los bloques que usan las inserciones del plan (coordenadas locales), por nombre.</summary>
        public Dictionary<string, List<DrawPrim>> Blocks = new Dictionary<string, List<DrawPrim>>(StringComparer.OrdinalIgnoreCase);

        public int Count { get { return Items.Count; } }

        public DrawPrim Add(DrawPrim p) { Items.Add(p); return p; }

        public void AddRange(IEnumerable<DrawPrim> ps) { Items.AddRange(ps); }

        /// <summary>Clave de recuento «TIPO;CAPA» en mayúsculas del tipo (por ejemplo <c>LINE;PERTRAN-EJE</c>).</summary>
        public static string Key(DrawPrim p)
        {
            string k;
            switch (p.Kind)
            {
                case DrawKind.Line: k = "LINE"; break;
                case DrawKind.Text: k = "TEXT"; break;
                case DrawKind.Circle: k = "CIRCLE"; break;
                case DrawKind.Insert: k = "INSERT"; break;
                case DrawKind.Point: k = "POINT"; break;
                default: k = "POLYLINE"; break;
            }
            return k + ";" + p.Layer;
        }

        /// <summary>Número de primitivas por «TIPO;CAPA».</summary>
        public Dictionary<string, int> CountsByKindLayer()
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var p in Items) { string k = Key(p); int n; d.TryGetValue(k, out n); d[k] = n + 1; }
            return d;
        }

        /// <summary>Diferencias de recuento con otro plan: líneas «clave: este ≠ otro» (vacío si coinciden).</summary>
        public List<string> DiffCounts(DrawPlan other)
        {
            var a = CountsByKindLayer(); var b = other.CountsByKindLayer();
            var res = new List<string>();
            foreach (string k in a.Keys.Union(b.Keys).OrderBy(x => x, StringComparer.Ordinal))
            {
                int x, y; a.TryGetValue(k, out x); b.TryGetValue(k, out y);
                if (x != y) res.Add(k + ": " + x + " ≠ " + y);
            }
            return res;
        }

        /// <summary>Copia desplazada (dx, dy) de todo el plan.</summary>
        public DrawPlan Translated(double dx, double dy)
        {
            var r = new DrawPlan();
            foreach (var p in Items)
            {
                var c = p.Clone();
                for (int i = 0; i < c.Points.Count; i++) c.Points[i] = new XYZ(c.Points[i].X + dx, c.Points[i].Y + dy, c.Points[i].Z);
                r.Items.Add(c);
            }
            return r;
        }

        /// <summary>Envolvente 2D de todos los puntos de las primitivas.</summary>
        public Bounds2 Extents()
        {
            var b = Bounds2.Empty;
            foreach (var p in Items) foreach (var q in p.Points) b.Add(q.X, q.Y);
            return b;
        }

        public IEnumerable<DrawPrim> OnLayer(string layer) { return Items.Where(p => string.Equals(p.Layer, layer, StringComparison.OrdinalIgnoreCase)); }

        public IEnumerable<DrawPrim> OfKind(DrawKind kind) { return Items.Where(p => p.Kind == kind); }
    }
}
