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

    /// <summary>
    /// Disposición de la matriz. T0.3: esqueleto con la firma definitiva; las reglas se implementan en T1.1.
    /// </summary>
    public static class CrossLayout
    {
        /// <summary>Margen horizontal entre celdas contiguas (paso = longitud + 4) [APP §44.1].</summary>
        public const double GapX = 4;
        /// <summary>Margen vertical entre celdas contiguas (paso = altura + 14) [APP §41.2, §44.1].</summary>
        public const double GapY = 14;

        /// <summary>
        /// Filas y columnas propuestas para <paramref name="n"/> perfiles: <b>regla propia</b> (spec 034b, hueco 2), editable:
        /// filas = ⌈√(1,15·n)⌉ y columnas = ⌈n / filas⌉. Reproduce 15 × 13 con 194 perfiles; con 7 da 3 × 3, no el 4 × 2 de el programa de referencia.
        /// </summary>
        public static void ProposeGrid(int n, out int rows, out int columns)
        {
            throw new NotImplementedException("T1.1");
        }

        /// <summary>
        /// Longitud de la celda propuesta a partir del perfil más ancho: <b>regla propia</b> máx(22, 2·máx|distancia| redondeada hacia arriba + 6).
        /// Reproduce 22 con <c>Solera8.TRA</c> y 66 con los perfiles de ±30 de <c>Solera2_Solera.TRA</c> [APP §41.2, §44.1].
        /// </summary>
        public static double CellLengthFor(TraDocument doc, double pkStart, double pkEnd)
        {
            throw new NotImplementedException("T1.1");
        }

        /// <summary>Disposición completa: filas × columnas, celda, paso y posición de cada perfil con origen en la esquina superior izquierda.</summary>
        public static CrossLayoutInfo Build(TraDocument doc, CrossDrawOptions options, XYZ origin)
        {
            throw new NotImplementedException("T1.1");
        }
    }
}
