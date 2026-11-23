using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Sentido de la numeración de las hojas (spec 029a, RF-2; observado en el programa de referencia, Funciones_probadas §36).</summary>
    public enum NumberingSense
    {
        /// <summary>Filas de arriba abajo, cada una de izquierda a derecha.</summary>
        SupIzqDcha,
        /// <summary>Columnas de izquierda a derecha, cada una de arriba abajo.</summary>
        SupIzqAbajo,
        /// <summary>Filas de abajo arriba, cada una de izquierda a derecha.</summary>
        InfIzqArriba,
    }

    /// <summary>Una hoja de la matriz: <c>Row</c> cuenta desde abajo (la fila 0 es la inferior) y <c>Col</c> desde la izquierda.</summary>
    public sealed class Sheet
    {
        public int Index, Col, Row;
        public double X0, Y0, X1, Y1;

        /// <summary>Punto de inserción del texto de la hoja: (x0 + 0,4·ancho, y0 + 0,4·alto) [APP §36].</summary>
        public XYZ LabelPoint() { return new XYZ(X0 + 0.4 * (X1 - X0), Y0 + 0.4 * (Y1 - Y0), 0); }

        public bool Contains(double x, double y) { return x >= X0 && x <= X1 && y >= Y0 && y <= Y1; }
    }

    /// <summary>
    /// Matriz de hojas de un esquema (spec 029a, RF-1): la dimensión efectiva de cada hoja es el parámetro × escala / 1000,
    /// el origen es la esquina inferior izquierda de la ventana redondeada hacia abajo al múltiplo de «Redondeo» y la matriz cubre la ventana.
    /// </summary>
    public sealed class SheetGrid
    {
        public double OriginX, OriginY, SheetWidth, SheetHeight;
        public int Rows, Cols;
        public List<Sheet> Sheets = new List<Sheet>();

        public static double TextHeight(double textHeight, double scale) { return textHeight * scale / 1000.0; }

        static void CheckArgs(double width, double height, double scale)
        {
            if (!(width > 0) || !(height > 0)) throw new ArgumentException("La anchura y la altura de la hoja deben ser positivas.");
            if (!(scale > 0)) throw new ArgumentException("La escala debe ser positiva.");
        }

        /// <summary>Estimación que muestra el cuadro de el programa de referencia («Hojas: 24 (Filas: 6, Columnas: 4)»): ventana / dimensión redondeada al entero más próximo.</summary>
        public static void Estimate(double xa, double ya, double xb, double yb, double width, double height, double scale, out int rows, out int cols)
        {
            CheckArgs(width, height, scale);
            double w = width * scale / 1000.0, h = height * scale / 1000.0;
            cols = Math.Max(1, (int)Math.Round(Math.Abs(xb - xa) / w, MidpointRounding.AwayFromZero));
            rows = Math.Max(1, (int)Math.Round(Math.Abs(yb - ya) / h, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// Reconstruye la matriz a partir de los marcos de un esquema ya dibujado (todos del mismo tamaño y alineados). <paramref name="present"/> relaciona el índice de
        /// cada celda de la matriz con la posición del marco en <paramref name="frames"/>; las celdas sin marco no aparecen.
        /// </summary>
        public static SheetGrid FromFrames(IList<Sheet> frames, out Dictionary<int, int> present)
        {
            if (frames == null || frames.Count == 0) throw new ArgumentException("No hay marcos de hojas.");
            double w = frames.Select(f => f.X1 - f.X0).OrderBy(v => v).ElementAt(frames.Count / 2), h = frames.Select(f => f.Y1 - f.Y0).OrderBy(v => v).ElementAt(frames.Count / 2);
            if (!(w > 0) || !(h > 0)) throw new ArgumentException("Los marcos de las hojas no tienen dimensión.");
            var g = new SheetGrid { SheetWidth = w, SheetHeight = h, OriginX = frames.Min(f => f.X0), OriginY = frames.Min(f => f.Y0) };
            g.Cols = Math.Max(1, (int)Math.Round((frames.Max(f => f.X1) - g.OriginX) / w));
            g.Rows = Math.Max(1, (int)Math.Round((frames.Max(f => f.Y1) - g.OriginY) / h));
            for (int r = 0; r < g.Rows; r++)
                for (int c = 0; c < g.Cols; c++)
                    g.Sheets.Add(new Sheet
                    {
                        Index = r * g.Cols + c, Col = c, Row = r,
                        X0 = g.OriginX + c * w, Y0 = g.OriginY + r * h, X1 = g.OriginX + (c + 1) * w, Y1 = g.OriginY + (r + 1) * h,
                    });
            present = new Dictionary<int, int>();
            for (int i = 0; i < frames.Count; i++)
            {
                int c = (int)Math.Round((frames[i].X0 - g.OriginX) / w), r = (int)Math.Round((frames[i].Y0 - g.OriginY) / h);
                if (c >= 0 && r >= 0 && c < g.Cols && r < g.Rows) present[r * g.Cols + c] = i;
            }
            return g;
        }

        public static SheetGrid Create(double xa, double ya, double xb, double yb, double width, double height, double scale, double rounding)
        {
            CheckArgs(width, height, scale);
            if (rounding < 0) throw new ArgumentException("El redondeo no puede ser negativo.");
            double x0 = Math.Min(xa, xb), y0 = Math.Min(ya, yb), x1 = Math.Max(xa, xb), y1 = Math.Max(ya, yb);
            var g = new SheetGrid { SheetWidth = width * scale / 1000.0, SheetHeight = height * scale / 1000.0 };
            g.OriginX = rounding > 0 ? Math.Floor(x0 / rounding + 1e-9) * rounding : x0;
            g.OriginY = rounding > 0 ? Math.Floor(y0 / rounding + 1e-9) * rounding : y0;
            g.Cols = Math.Max(1, (int)Math.Ceiling((x1 - g.OriginX) / g.SheetWidth - 1e-9));
            g.Rows = Math.Max(1, (int)Math.Ceiling((y1 - g.OriginY) / g.SheetHeight - 1e-9));
            for (int r = 0; r < g.Rows; r++)
                for (int c = 0; c < g.Cols; c++)
                    g.Sheets.Add(new Sheet
                    {
                        Index = r * g.Cols + c, Col = c, Row = r,
                        X0 = g.OriginX + c * g.SheetWidth, Y0 = g.OriginY + r * g.SheetHeight,
                        X1 = g.OriginX + (c + 1) * g.SheetWidth, Y1 = g.OriginY + (r + 1) * g.SheetHeight,
                    });
            return g;
        }
    }

    /// <summary>Numeración de las hojas existentes en los tres sentidos de el programa de referencia (spec 029a, RF-2).</summary>
    public static class SheetNumbering
    {
        /// <summary>Devuelve <c>Index de la hoja → número</c> (desde 1) contando solo las hojas dadas.</summary>
        public static Dictionary<int, int> Number(IEnumerable<Sheet> sheets, NumberingSense sense)
        {
            IEnumerable<Sheet> ordered;
            switch (sense)
            {
                case NumberingSense.SupIzqAbajo: ordered = sheets.OrderBy(s => s.Col).ThenByDescending(s => s.Row); break;
                case NumberingSense.InfIzqArriba: ordered = sheets.OrderBy(s => s.Row).ThenBy(s => s.Col); break;
                default: ordered = sheets.OrderByDescending(s => s.Row).ThenBy(s => s.Col); break;
            }
            var d = new Dictionary<int, int>();
            int n = 1;
            foreach (var s in ordered) d[s.Index] = n++;
            return d;
        }

        /// <summary>Texto de la hoja: prefijo + número con al menos 2 cifras («h01», «h123») [APP §36].</summary>
        public static string Label(string prefix, int number)
        {
            return (prefix ?? "") + number.ToString("D2", CultureInfo.InvariantCulture);
        }
    }
}
