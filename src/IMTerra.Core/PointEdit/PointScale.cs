using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una inserción de bloque del dibujo tal como la necesita <see cref="PointScale.MatchBlocks"/>.</summary>
    public class BlockInsert
    {
        public string Name = "";
        public double X, Y;
        public double ScaleX = 1, ScaleY = 1, ScaleZ = 1;
        /// <summary>Giro en radianes.</summary>
        public double Rotation;
        public object Tag;
        /// <summary>El punto con el que coincide (lo rellena <see cref="PointScale.MatchBlocks"/>; el más cercano si hay varios).</summary>
        public EditPoint Point;
    }

    /// <summary>
    /// <i>Cambiar Escala</i> (spec 054, RF-2, D-3): la altura de los textos en unidades del dibujo es el valor del campo y, al cambiar la escala, se
    /// recalcula × nueva / vieja (conserva el tamaño en el papel) [APP §70]; el factor de cada punto; y qué bloques «coinciden con un punto».
    /// </summary>
    public static class PointScale
    {
        /// <summary>Nombres de bloque que nunca se escalan como «bloque que coincide»: el propio punto y la base de replanteo (su escala es la anamorfosis).</summary>
        public static readonly string[] Excluded = { "ITCP_PUNTO", "BASE" };

        /// <summary>Tolerancia en planta para que un bloque coincida con un punto (1 mm, como la 053).</summary>
        public const double MatchTolerance = 0.001;

        /// <summary>Altura nueva al pasar de la escala 1:<paramref name="oldScale"/> a 1:<paramref name="newScale"/>.</summary>
        public static double HeightForScale(double height, double oldScale, double newScale)
        {
            if (!(oldScale > 0) || !(newScale > 0)) return height;
            return height * newScale / oldScale;
        }

        /// <summary>Factor que lleva un punto de su altura actual a la nueva (1 si alguna no es válida).</summary>
        public static double Factor(double currentHeight, double newHeight)
        {
            if (!(currentHeight > 0) || !(newHeight > 0) || double.IsInfinity(currentHeight) || double.IsInfinity(newHeight)) return 1;
            return newHeight / currentHeight;
        }

        /// <summary>¿Escala no uniforme (en X e Y) o girado? Así quedan los bloques que el programa de referencia dibuja con dos o tres puntos.</summary>
        public static bool IsTwoThreePoint(BlockInsert b)
        {
            double sx = Math.Abs(b.ScaleX), sy = Math.Abs(b.ScaleY);
            bool uniform = Math.Abs(sx - sy) <= 1e-9 * Math.Max(1, Math.Max(sx, sy));
            double r = b.Rotation % (2 * Math.PI);
            bool rotated = Math.Abs(r) > 1e-9 && Math.Abs(Math.Abs(r) - 2 * Math.PI) > 1e-9;
            return !uniform || rotated;
        }

        /// <summary>
        /// Los bloques insertados a ≤ 1 mm en planta de alguno de los puntos, sin <c>ITCP_PUNTO</c> ni <c>BASE</c> y, si
        /// <paramref name="skipTwoThreePoint"/>, sin los de escala no uniforme o girados.
        /// </summary>
        public static List<BlockInsert> MatchBlocks(IEnumerable<BlockInsert> blocks, IEnumerable<EditPoint> points, bool skipTwoThreePoint)
        {
            // Rejilla de celdas de 1 mm con los puntos; cada bloque mira las 9 celdas vecinas y se queda con el más cercano
            const double tol = MatchTolerance;
            var cells = new Dictionary<long, List<EditPoint>>();
            Func<double, long> cell = v => (long)Math.Floor(v / tol);
            Func<long, long, long> key = (i, j) => unchecked(i * 1000003L + j);
            foreach (var p in points)
            {
                long k = key(cell(p.X), cell(p.Y));
                List<EditPoint> l;
                if (!cells.TryGetValue(k, out l)) { l = new List<EditPoint>(1); cells[k] = l; }
                l.Add(p);
            }
            var res = new List<BlockInsert>();
            foreach (var b in blocks)
            {
                if (Excluded.Any(n => string.Equals(n, (b.Name ?? "").Trim(), StringComparison.OrdinalIgnoreCase))) continue;
                if (skipTwoThreePoint && IsTwoThreePoint(b)) continue;
                long cx = cell(b.X), cy = cell(b.Y);
                EditPoint best = null; double bd = double.MaxValue;
                for (long i = cx - 1; i <= cx + 1; i++)
                    for (long j = cy - 1; j <= cy + 1; j++)
                    {
                        List<EditPoint> l;
                        if (!cells.TryGetValue(key(i, j), out l)) continue;
                        foreach (var p in l)
                        {
                            double d = (p.X - b.X) * (p.X - b.X) + (p.Y - b.Y) * (p.Y - b.Y);
                            if (d <= tol * tol + 1e-18 && d < bd) { bd = d; best = p; }
                        }
                    }
                if (best != null) { b.Point = best; res.Add(b); }
            }
            return res;
        }
    }
}
