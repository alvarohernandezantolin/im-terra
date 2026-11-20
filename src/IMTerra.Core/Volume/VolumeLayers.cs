using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Capa de volúmenes: franja del desmonte o del terraplén delimitada por su profundidad acumulada (m) bajo la
    /// primera superficie. El reparto exacto de el programa de referencia no es observable (solo sale por su listado externo): este es el
    /// diseño de IM-Terra, «Separación» = profundidad acumulada.
    /// </summary>
    public sealed class VolumeLayer
    {
        public string Name;
        /// <summary>Profundidad acumulada del límite inferior de la capa (m).</summary>
        public double Depth;
    }

    /// <summary>Lectura y escritura de capas como texto: «nombre=profundidad» separadas por «;» (p. ej. «Vegetal=0.3;Roca=2»).</summary>
    public static class VolumeLayerText
    {
        /// <summary>Lista de capas desde el texto; vacío = sin capas. Lanza <see cref="VolumeException"/> si algún elemento no es válido.</summary>
        public static System.Collections.Generic.List<VolumeLayer> Parse(string text)
        {
            var list = new System.Collections.Generic.List<VolumeLayer>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            foreach (string raw in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string item = raw.Trim();
                if (item.Length == 0) continue;
                int eq = item.LastIndexOf('=');
                double depth;
                if (eq <= 0 || !double.TryParse(item.Substring(eq + 1).Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out depth))
                    throw new VolumeException("La capa «" + item + "» no tiene el formato nombre=profundidad (por ejemplo A=0.5).");
                list.Add(new VolumeLayer { Name = item.Substring(0, eq).Trim(), Depth = depth });
            }
            return list;
        }

        /// <summary>Texto de una lista de capas, ordenadas por profundidad.</summary>
        public static string Format(System.Collections.Generic.IEnumerable<VolumeLayer> layers)
        {
            if (layers == null) return "";
            var sorted = new System.Collections.Generic.List<VolumeLayer>(layers);
            sorted.Sort((a, b) => a.Depth.CompareTo(b.Depth));
            var parts = new System.Collections.Generic.List<string>();
            foreach (var l in sorted) parts.Add(l.Name + "=" + l.Depth.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            return string.Join(";", parts);
        }
    }

    /// <summary>Volumen de una capa (con el factor aplicado).</summary>
    public sealed class VolumeLayerResult
    {
        public string Name;
        public double Depth;
        public double Volume;
    }

    /// <summary>Acumulador del reparto por capas (interno).</summary>
    internal sealed class VolumeLayerAcc
    {
        readonly string[] _names;
        readonly double[] _depth, _vol;
        double _rest;

        VolumeLayerAcc(List<VolumeLayer> layers)
        {
            var sorted = new List<VolumeLayer>(layers);
            sorted.Sort((a, b) => a.Depth.CompareTo(b.Depth));
            _names = new string[sorted.Count]; _depth = new double[sorted.Count]; _vol = new double[sorted.Count];
            for (int i = 0; i < sorted.Count; i++) { _names[i] = sorted[i].Name; _depth[i] = sorted[i].Depth; }
        }

        /// <summary>Valida las capas y crea el acumulador; null si no hay capas.</summary>
        public static VolumeLayerAcc Create(List<VolumeLayer> layers)
        {
            if (layers == null || layers.Count == 0) return null;
            return new VolumeLayerAcc(layers);
        }

        /// <summary>Reparte la altura <paramref name="depth"/> (diferencia de la celda) sobre el área <paramref name="area"/>.</summary>
        public void Add(double depth, double area)
        {
            double lo = 0;
            for (int k = 0; k < _depth.Length; k++)
            {
                double take = Math.Min(depth, _depth[k]) - lo;
                if (take > 0) _vol[k] += take * area;
                lo = _depth[k];
                if (depth <= lo) return;
            }
            _rest += (depth - lo) * area;
        }

        public void Fill(List<VolumeLayerResult> into, out double rest)
        {
            for (int k = 0; k < _depth.Length; k++) into.Add(new VolumeLayerResult { Name = _names[k], Depth = _depth[k], Volume = _vol[k] });
            rest = _rest;
        }
    }
}
