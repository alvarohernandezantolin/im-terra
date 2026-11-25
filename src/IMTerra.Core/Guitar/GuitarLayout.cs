using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de dibujo de la guitarra (spec 035, RF-5).</summary>
    public sealed class GuitarLayoutOptions
    {
        /// <summary>Prefijo de las capas: <c>PERLONG-GUIT-LINEA</c> (rayas y pendientes) y <c>PERLONG-GUIT-LINEASEP</c> (marcas, textos y títulos) [APP §46].</summary>
        public string LayerPrefix = "PERLONG";
        public string TextStyle = "Standard";
        public double TextHeight = 2, TitleHeight = 3;
        /// <summary>Distancia de los títulos a la izquierda del origen [APP §46].</summary>
        public double TitleOffset = 63;
        /// <summary>Distancia mínima entre textos verticales consecutivos de una fila (0 = sin control) [spec 034b, control de solapes].</summary>
        public double OverlapControl;
    }

    /// <summary>Resultado de la disposición.</summary>
    public sealed class GuitarLayoutResult
    {
        public DrawPlan Plan = new DrawPlan();
        /// <summary>Ordenada de la línea inferior de la guitarra.</summary>
        public double BottomY;
        public double Height;
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Disposición de una guitarra como primitivas independientes del CAD, con la geometría observada en el programa de referencia con la guitarra <c>REF</c> [APP §46]:
    /// las filas bajan desde <c>yTop</c> en el orden de la lista, con una raya a la altura de la parte inferior de cada una y una marca de 0,24 en cada
    /// distancia; los textos son verticales (giro 90°), de altura 2, justificados a la derecha con su extremo 1 por debajo de la raya superior de la fila;
    /// los títulos, de altura 3, a 63 a la izquierda del origen. Las pendientes van en una fila de 6, horizontales si caben y verticales si no.
    /// </summary>
    public static class GuitarLayout
    {
        /// <summary>
        /// <paramref name="x0"/> es la abscisa de la distancia 0 y <paramref name="yTop"/> la ordenada de la parte superior de la primera fila.
        /// </summary>
        public static GuitarLayoutResult Build(GuitarDefinition g, GuitarData data, double x0, double yTop, GuitarLayoutOptions o)
        {
            if (o == null) o = new GuitarLayoutOptions();
            var res = new GuitarLayoutResult();
            string lLine = o.LayerPrefix + "-GUIT-LINEA", lSep = o.LayerPrefix + "-GUIT-LINEASEP";
            double h = o.TextHeight, half = h / 2;
            double xl = x0 - 1;                       // las rayas, las marcas y los textos van 1 a la izquierda de la distancia [APP §46]
            var marks = data.Marks;
            double xEnd = marks.Count > 0 ? xl + marks.Max() : xl;
            double yTopRow = yTop;
            foreach (var e in g.Active)
            {
                double rh = e.RowHeight > 0 ? e.RowHeight : (e.Type == GuitarElementType.Slopes ? 6 : 16);
                double yBot = yTopRow - rh;
                bool slopes = e.Type == GuitarElementType.Slopes;
                string layerTxt = slopes ? lLine : lSep;
                var cells = GuitarRows.Compute(e, data, res.Warnings);

                // Raya inferior de la fila
                res.Plan.Add(DrawPrim.Line(lLine, new XYZ(xl, yBot, 0), new XYZ(xEnd, yBot, 0)));
                // Marcas
                if (slopes)
                {
                    var xs = new List<double>();
                    if (cells.Count > 0) xs.Add(cells[0].D);
                    foreach (var c in cells) xs.Add(c.D2);
                    foreach (double d in xs) res.Plan.Add(DrawPrim.Line(lSep, new XYZ(xl + d, yBot - 0.24, 0), new XYZ(xl + d, yBot + 0.24, 0)));
                    if (cells.Count > 0) res.Plan.Add(DrawPrim.Line(lSep, new XYZ(xl + cells[0].D, yBot - 0.24, 0), new XYZ(xl + cells[0].D, yBot + 0.24, 0)));   // el primero se repite, como en el programa de referencia
                }
                else
                    foreach (double d in marks) res.Plan.Add(DrawPrim.Line(lSep, new XYZ(xl + d, yBot - 0.12, 0), new XYZ(xl + d, yBot + 0.12, 0)));

                // Textos
                double lastX = double.NegativeInfinity;
                foreach (var c in cells)
                {
                    if (c.Text.Length == 0) continue;
                    if (c.IsSpan)
                    {
                        double cx = xl + (c.D + c.D2) / 2, len = c.D2 - c.D;
                        double width = c.Text.Length * 0.3091 * h;     // anchura del texto con la fuente por defecto [APP §46]
                        if (len >= 3 * width)
                            res.Plan.Add(DrawPrim.TextAt(layerTxt, c.Text, new XYZ(cx - width, yBot + 1.5, 0), new XYZ(cx, yBot + 1.5, 0), h, 0, 2, 0, o.TextStyle, 7));
                        else
                            res.Plan.Add(DrawPrim.TextAt(layerTxt, c.Text, new XYZ(cx + half, yBot + rh / 2, 0), new XYZ(cx, yBot + rh / 2, 0), h, Math.PI / 2, 2, 0, o.TextStyle, 7));
                        continue;
                    }
                    double x = xl + c.D;
                    if (o.OverlapControl > 0 && x - lastX < o.OverlapControl) continue;
                    lastX = x;
                    res.Plan.Add(DrawPrim.TextAt(layerTxt, c.Text, new XYZ(x + half, yTopRow - 1, 0), new XYZ(x, yTopRow - 1, 0), h, Math.PI / 2, 2, 0, o.TextStyle, 7));
                }
                // Título
                string title = string.IsNullOrEmpty(e.Title) ? GuitarDefinition.NameOf(e.Type) : e.Title;
                res.Plan.Add(DrawPrim.TextAt(layerTxt, title, new XYZ(xl - o.TitleOffset, yBot + 0.4348 * rh, 0), new XYZ(0, 0, 0), o.TitleHeight, 0, 0, 0, o.TextStyle, 7));
                yTopRow = yBot;
            }
            res.BottomY = yTopRow;
            res.Height = yTop - yTopRow;
            return res;
        }
    }
}
