using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una celda de la matriz de perfiles: posición del ángulo superior izquierdo y del eje vertical del perfil.</summary>
    public sealed class CrossCell
    {
        /// <summary>Índice del perfil dentro del fichero (0 = primero).</summary>
        public int Index;
        /// <summary>Número de orden dentro de la matriz (1 = primero dibujado).</summary>
        public int Number;
        public TraProfile Profile;
        public int Row, Column;
        /// <summary>Esquina superior izquierda de la celda (X, Y).</summary>
        public double Left, Top;
        /// <summary>X del eje del perfil (centro de la celda).</summary>
        public double AxisX;
    }

    /// <summary>Disposición de la matriz de perfiles (spec 034b, RF-1) [APP §41.2, §44.1, §44.3].</summary>
    public sealed class CrossLayoutInfo
    {
        public int Rows, Columns;
        public double CellLength, CellHeight, PitchX, PitchY;
        public List<CrossCell> Cells = new List<CrossCell>();
    }

    /// <summary>Disposición de la matriz de perfiles de un <c>.TRA</c>.</summary>
    public static class CrossLayout
    {
        /// <summary>Margen horizontal entre celdas contiguas (paso = longitud + 4) [APP §44.1].</summary>
        public const double GapX = 4;
        /// <summary>Margen vertical entre celdas contiguas (paso = altura + 14) [APP §41.2, §44.1].</summary>
        public const double GapY = 14;
        /// <summary>Longitud mínima de celda [APP §44.1: 22 con perfiles de 10,6 m].</summary>
        public const double MinCellLength = 22;

        /// <summary>
        /// Filas y columnas propuestas para <paramref name="n"/> perfiles: <b>regla propia</b> (spec 034b, hueco 2), editable:
        /// filas = ⌈√(1,15·n)⌉ (1 con un solo perfil) y columnas = ⌈n / filas⌉. Reproduce 15 × 13 con 194 perfiles; con 7 da 3 × 3, no el 4 × 2 de el programa de referencia.
        /// </summary>
        public static void ProposeGrid(int n, out int rows, out int columns)
        {
            if (n < 1) n = 1;
            if (n <= 1) { rows = 1; columns = 1; return; }
            rows = (int)Math.Ceiling(Math.Sqrt(1.15 * n) - 1e-9);
            if (rows < 1) rows = 1;
            columns = (n + rows - 1) / rows;
        }

        /// <summary>Perfiles del rango de PK (0 en <paramref name="pkEnd"/> = hasta el último).</summary>
        public static List<int> Select(TraDocument doc, double pkStart, double pkEnd)
        {
            var res = new List<int>();
            for (int i = 0; i < doc.Profiles.Count; i++)
            {
                double pk = doc.Profiles[i].Pk;
                if (pk < pkStart - 1e-6) continue;
                if (pkEnd > 0 && pk > pkEnd + 1e-6) continue;
                res.Add(i);
            }
            return res;
        }

        /// <summary>
        /// Longitud de la celda propuesta a partir del perfil más ancho: <b>regla propia</b> máx(22, ⌈2·máx|distancia|⌉ + 6).
        /// Reproduce 22 con <c>Solera8.TRA</c> y 66 con los perfiles de ±30 de <c>Solera2_Solera.TRA</c> [APP §41.2, §44.1].
        /// </summary>
        public static double CellLengthFor(TraDocument doc, double pkStart, double pkEnd)
        {
            double m = 0;
            foreach (int i in Select(doc, pkStart, pkEnd))
                foreach (var p in doc.Profiles[i].Points) m = Math.Max(m, Math.Abs(p.Offset));
            return Math.Max(MinCellLength, Math.Ceiling(2 * m - 1e-9) + 6);
        }

        /// <summary>Disposición completa: filas × columnas, celda, paso y posición de cada perfil; <paramref name="origin"/> es la esquina superior izquierda.</summary>
        public static CrossLayoutInfo Build(TraDocument doc, CrossDrawOptions options, XYZ origin)
        {
            var idx = Select(doc, options.PkStart, options.PkEnd);
            int n = idx.Count;
            var L = new CrossLayoutInfo();
            int rows = options.Rows, cols = options.Columns;
            if (rows <= 0 && cols <= 0) ProposeGrid(n, out rows, out cols);
            else if (rows <= 0) rows = (n + cols - 1) / cols;
            else if (cols <= 0) cols = (n + rows - 1) / rows;
            L.Rows = Math.Max(1, rows); L.Columns = Math.Max(1, cols);
            L.CellLength = options.CellLength > 0 ? options.CellLength : CellLengthFor(doc, options.PkStart, options.PkEnd);
            L.CellHeight = options.CellHeight;
            L.PitchX = L.CellLength + GapX;
            L.PitchY = L.CellHeight + GapY;
            for (int k = 0; k < n; k++)
            {
                int col = k / L.Rows, r = k % L.Rows;
                int row = options.Order == DrawOrder.Inverted ? L.Rows - 1 - r : r;
                var c = new CrossCell { Index = idx[k], Number = k + 1, Profile = doc.Profiles[idx[k]], Row = row, Column = col };
                c.Left = origin.X + col * L.PitchX;
                c.Top = origin.Y - row * L.PitchY;
                c.AxisX = c.Left + L.CellLength / 2;
                L.Cells.Add(c);
            }
            return L;
        }
    }
}
