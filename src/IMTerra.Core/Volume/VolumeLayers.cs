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
