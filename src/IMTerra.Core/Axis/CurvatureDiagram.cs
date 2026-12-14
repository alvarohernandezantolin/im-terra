using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>
    /// «Dibujar Diagrama Curvatura» de el programa de referencia (spec 061, RF-4; §77.4): línea base, polilínea de curvatura (ordenada = Factor / R con el signo del radio) y
    /// textos con los PK y los elementos.
    /// </summary>
    public sealed class CurvatureDiagram
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public const string LineLayer = "PERLONG-CURVATURA", TextLayer = "PERLONG-CURVATURA_TEXTOS";

        /// <summary>Línea base del diagrama (a escala 1 m por metro de PK).</summary>
        public double BaseX1, BaseY1, BaseX2, BaseY2;
        /// <summary>Vértices de la polilínea (sin bulges); cada elemento aporta su inicio y su final.</summary>
        public readonly List<double[]> Polyline = new List<double[]>();
        /// <summary>Textos de los PK y de los elementos (capa de textos) y nombre del eje (capa actual).</summary>
        public readonly List<DimText> Texts = new List<DimText>();
        public DimText Name;

        /// <summary>PK final propuesto por el programa de referencia: el del eje truncado a milésimas (762,798 → 762,797).</summary>
        public static double DefaultPkEnd(PlanAxis axis) { return Math.Floor(axis.EndPk * 1000 - 0.5) / 1000.0; }

        static string F3(double v) { return Math.Round(v, 3).ToString("0.000", Inv).Replace("-0.000", "0.000"); }

        /// <param name="insertX">Punto de inserción: el inicio de la línea base.</param>
        public static CurvatureDiagram Build(PlanAxis axis, double pkStart, double pkEnd, double factor, double textHeight, double insertX, double insertY, string axisName = null)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            if (!(pkEnd > pkStart)) throw new ArgumentException("el PK final debe ser mayor que el inicial");
            if (double.IsNaN(factor) || factor == 0) throw new ArgumentException("el factor de curvatura debe ser distinto de 0");
            var d = new CurvatureDiagram { BaseX1 = insertX, BaseY1 = insertY, BaseX2 = insertX + (pkEnd - pkStart), BaseY2 = insertY };
            double h = textHeight;
            double lastY = insertY;
            foreach (var e in axis.Elements)
            {
                double s0 = Math.Max(pkStart, e.Pk), s1 = Math.Min(pkEnd, e.EndPk);
                if (s1 <= s0 + 1e-9) continue;
                double x0 = insertX + (s0 - pkStart), x1 = insertX + (s1 - pkStart);
                double y0 = insertY + factor * Curvature(e, s0 - e.Pk), y1 = insertY + factor * Curvature(e, s1 - e.Pk);
                d.Polyline.Add(new[] { x0, y0 }); d.Polyline.Add(new[] { x1, y1 });
                // PK del inicio del elemento (vertical; a la derecha si la curvatura es negativa, para que el texto salga hacia abajo)
                d.Texts.Add(new DimText { Text = " " + F3(s0) + " ", Layer = TextLayer, X = x0, Y = y0, Height = h, Rotation = Math.PI / 2, HAlign = y0 < insertY - 1e-9 ? 2 : 0, VAlign = 2 });
                // textos del elemento en el punto medio, a ±h de la recta del diagrama
                double mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
                double phi = Math.Atan2(y1 - y0, x1 - x0);
                double ux = -Math.Sin(phi), uy = Math.Cos(phi);
                double rot = phi < 0 ? phi + 2 * Math.PI : phi;
                string label = e.Kind == AxisKind.Line ? "RECTA" : e.Kind == AxisKind.Arc ? "R=" + F3(e.Radius) : "A=" + F3(e.ClothoidA);
                d.Texts.Add(new DimText { Text = "L=" + F3(s1 - s0), Layer = TextLayer, X = mx - ux * h, Y = my - uy * h, Height = h, Rotation = rot, HAlign = 4, VAlign = 0 });
                d.Texts.Add(new DimText { Text = label, Layer = TextLayer, X = mx + ux * h, Y = my + uy * h, Height = h, Rotation = rot, HAlign = 4, VAlign = 0 });
                lastY = y1;
            }
            d.Texts.Add(new DimText { Text = " " + F3(pkEnd) + " ", Layer = TextLayer, X = d.BaseX2, Y = lastY, Height = h, Rotation = Math.PI / 2, HAlign = lastY < insertY - 1e-9 ? 2 : 0, VAlign = 2 });
            if (!string.IsNullOrEmpty(axisName))
                d.Name = new DimText { Text = axisName, Layer = null, X = insertX, Y = insertY, Height = 2 * h, Rotation = 0, HAlign = 2, VAlign = 0 };
            return d;
        }

        /// <summary>Curvatura con signo (1/R; 0 en recta o en el extremo de curvatura 0 de una clotoide) a la distancia s del inicio del elemento.</summary>
        static double Curvature(AxisElement e, double s)
        {
            double r = e.RadiusAt(s);
            return r == 0 || double.IsInfinity(r) ? 0 : 1.0 / r;
        }
    }
}
