using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>De dónde sale la profundidad de una prospección (spec 048, RF-2).</summary>
    public enum BoreholeDepthMode
    {
        /// <summary>Cota de una superficie menos la cota del punto.</summary>
        Surface,
        /// <summary>La cota del punto es la profundidad.</summary>
        ZCoordinate,
        /// <summary>Un valor escrito, el mismo para todos.</summary>
        Manual,
        /// <summary>El valor que ocupa una posición de un código separado por comas.</summary>
        Code
    }

    /// <summary>Por qué un punto no recibe prospección (RF-3).</summary>
    public enum BoreholeSkip { None, NoElevation, OutsideSurface, NoCodeValue, CodeNotNumber }

    /// <summary>
    /// Las prospecciones de un punto (spec 048): una profundidad por capa de geotecnia. El nombre de la capa no distingue mayúsculas y se
    /// conserva el primero que se escribió; las capas mantienen el orden en que se añadieron (en el programa de referencia, una cadena por capa en el punto, §64).
    /// </summary>
    public sealed class Boreholes
    {
        readonly List<KeyValuePair<string, double>> _items = new List<KeyValuePair<string, double>>();

        public int Count { get { return _items.Count; } }

        public IEnumerable<string> Layers { get { return _items.Select(i => i.Key); } }

        int IndexOf(string layer)
        {
            for (int i = 0; i < _items.Count; i++)
                if (string.Equals(_items[i].Key, layer, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public bool TryGet(string layer, out double depth)
        {
            int i = IndexOf((layer ?? "").Trim());
            depth = i < 0 ? double.NaN : _items[i].Value;
            return i >= 0;
        }

        /// <summary>Guarda la profundidad de una capa; si ya la había, la sustituye (RF-4).</summary>
        public void Set(string layer, double depth)
        {
            string name = CleanName(layer);
            if (double.IsNaN(depth) || double.IsInfinity(depth)) throw new SurfaceException("La profundidad no es un número.");
            int i = IndexOf(name);
            if (i < 0) _items.Add(new KeyValuePair<string, double>(name, depth));
            else _items[i] = new KeyValuePair<string, double>(_items[i].Key, depth);
        }

        public bool Remove(string layer)
        {
            int i = IndexOf((layer ?? "").Trim());
            if (i >= 0) _items.RemoveAt(i);
            return i >= 0;
        }

        /// <summary>Las parejas capa-profundidad, para guardarlas en el punto.</summary>
        public List<KeyValuePair<string, double>> ToRecords() { return new List<KeyValuePair<string, double>>(_items); }

        /// <summary>De las parejas guardadas; las que no tengan nombre o número se descartan y de una capa repetida queda la última.</summary>
        public static Boreholes FromRecords(IEnumerable<KeyValuePair<string, double>> records)
        {
            var res = new Boreholes();
            if (records == null) return res;
            foreach (var r in records)
                if (!string.IsNullOrWhiteSpace(r.Key) && !double.IsNaN(r.Value) && !double.IsInfinity(r.Value)) res.Set(r.Key, r.Value);
            return res;
        }

        /// <summary>El nombre sin espacios de los extremos; no puede quedar vacío ni llevar caracteres de control.</summary>
        public static string CleanName(string layer)
        {
            string name = (layer ?? "").Trim();
            if (name.Length == 0) throw new SurfaceException("Escriba el nombre de la capa de geotecnia.");
            if (name.Length > 100 || name.Any(char.IsControl)) throw new SurfaceException("El nombre de la capa de geotecnia no es válido.");
            return name;
        }

        /// <summary>El primer «UGn» que no esté usado (RF-1).</summary>
        public static string NextName(IEnumerable<string> used)
        {
            var set = new HashSet<string>((used ?? new string[0]).Select(s => (s ?? "").Trim()), StringComparer.OrdinalIgnoreCase);
            int n = 1;
            while (set.Contains("UG" + n.ToString(CultureInfo.InvariantCulture))) n++;
            return "UG" + n.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// La profundidad de un punto según el modo (RF-2), o null y el motivo. <paramref name="codePosition"/> cuenta desde 1; los valores de
        /// un código van separados por comas y con punto decimal.
        /// </summary>
        public static double? Depth(BoreholeDepthMode mode, double x, double y, double z, string code, ISurface surface, double manual, int codePosition, out BoreholeSkip skip)
        {
            skip = BoreholeSkip.None;
            switch (mode)
            {
                case BoreholeDepthMode.Manual:
                    return manual;
                case BoreholeDepthMode.ZCoordinate:
                    if (double.IsNaN(z)) { skip = BoreholeSkip.NoElevation; return null; }
                    return z;
                case BoreholeDepthMode.Surface:
                    if (surface == null) throw new SurfaceException("No hay superficie con la que calcular la profundidad.");
                    if (double.IsNaN(z)) { skip = BoreholeSkip.NoElevation; return null; }
                    double ground;
                    if (!surface.TryGetZ(x, y, out ground)) { skip = BoreholeSkip.OutsideSurface; return null; }
                    return ground - z;
                default:
                    var parts = (code ?? "").Split(',');
                    string text = codePosition >= 1 && codePosition <= parts.Length ? parts[codePosition - 1].Trim() : "";
                    if (text.Length == 0) { skip = BoreholeSkip.NoCodeValue; return null; }
                    double v;
                    if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || double.IsNaN(v) || double.IsInfinity(v)) { skip = BoreholeSkip.CodeNotNumber; return null; }
                    return v;
            }
        }

        public static string SkipText(BoreholeSkip skip)
        {
            switch (skip)
            {
                case BoreholeSkip.NoElevation: return "sin cota";
                case BoreholeSkip.OutsideSurface: return "fuera de la superficie";
                case BoreholeSkip.NoCodeValue: return "sin valor en esa posición del código";
                case BoreholeSkip.CodeNotNumber: return "con un texto que no es un número en esa posición del código";
                default: return "";
            }
        }
    }

    /// <summary>Un punto con prospecciones, tal como se lista.</summary>
    public sealed class BoreholePoint
    {
        public string Name = "";
        public double X, Y, Z = double.NaN;
        public Boreholes Layers = new Boreholes();
    }
}
