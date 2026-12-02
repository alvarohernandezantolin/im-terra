using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una capa de líneas de rotura tal como la guardan los ficheros: nombre, color y tipo de línea.</summary>
    public sealed class RotLayer
    {
        public string Name = "";
        public int Color = 7;
        public string Linetype = "Continuous";
    }

    /// <summary>Una polilínea de rotura para el intercambio con ficheros (spec 051).</summary>
    public sealed class RotLine
    {
        public string Layer = "";
        /// <summary>Color de la polilínea; 256 es «PorCapa».</summary>
        public int Color = 256;
        public bool Closed;
        /// <summary>Polilínea 3D (con cota en cada vértice) o 2D (a cota 0).</summary>
        public bool Is3D = true;
        public List<XYZ> Pts = new List<XYZ>();
        /// <summary>Uno por vértice: el «bulge» del tramo que sale de él (0 es recto). En las 3D no hay arcos.</summary>
        public List<double> Bulges = new List<double>();

        public bool HasArcs { get { return Bulges.Any(b => Math.Abs(b) > 1e-12); } }

        public double BulgeAt(int i) { return i >= 0 && i < Bulges.Count ? Bulges[i] : 0; }

        /// <summary>Añade un vértice con el «bulge» de su tramo.</summary>
        public void Add(XYZ p, double bulge = 0)
        {
            while (Bulges.Count < Pts.Count) Bulges.Add(0);
            Pts.Add(p);
            Bulges.Add(bulge);
        }
    }

    /// <summary>Lo que se lee de un fichero de roturas: las capas, las polilíneas y los avisos con su número de línea.</summary>
    public sealed class RotFile
    {
        public List<RotLayer> Layers = new List<RotLayer>();
        public List<RotLine> Lines = new List<RotLine>();
        public List<string> Warnings = new List<string>();

        public RotLayer FindLayer(string name)
        {
            return Layers.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Utilidades comunes de los lectores y escritores de roturas.</summary>
    static class RotText
    {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Num(double v, int decimals)
        {
            string s = v.ToString("F" + decimals, Inv);
            return s == "-" + (0.0).ToString("F" + decimals, Inv) ? (0.0).ToString("F" + decimals, Inv) : s;
        }

        public static bool TryInt(string s, out int n) { return int.TryParse(s, NumberStyles.AllowLeadingSign, Inv, out n); }

        public static bool TryNum(string s, out double v) { return double.TryParse(s, NumberStyles.Float, Inv, out v) && !double.IsNaN(v) && !double.IsInfinity(v); }

        public static string[] Words(string s) { return s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); }

        /// <summary>Las líneas del texto, sin el BOM ni los finales de línea.</summary>
        public static string[] Lines(string text)
        {
            text = (text ?? "").TrimStart('﻿');
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }

        public static string Linetype(RotLayer l) { return string.IsNullOrWhiteSpace(l == null ? null : l.Linetype) ? "Continuous" : l.Linetype.Trim(); }
    }
}
