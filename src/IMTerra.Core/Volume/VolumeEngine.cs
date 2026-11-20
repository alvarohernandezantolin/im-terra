using System;
using System.Globalization;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>Cubicación entre dos superficies: por mallas (como el programa de referencia) o por triangulación exacta.</summary>
    public static class VolumeEngine
    {
        /// <summary>Dos mallas con exactamente la misma cuadrícula (origen, celda y dimensiones).</summary>
        public static bool IsSameGrid(GridDem a, GridDem b)
        {
            if (a == null || b == null) return false;
            return a.Cols == b.Cols && a.Rows == b.Rows
                && Near(a.X0, b.X0, a.Dx) && Near(a.Y0, b.Y0, a.Dy)
                && Near(a.Dx, b.Dx, a.Dx) && Near(a.Dy, b.Dy, a.Dy);
        }

        static bool Near(double u, double v, double scale) => Math.Abs(u - v) <= 1e-9 * Math.Max(1.0, scale);

        /// <summary>
        /// Extensión útil de una superficie para cubicar: la de sus nodos. En una malla, desde el primer hasta el último
        /// centro de celda (media celda por dentro de su borde); en una triangulación, su envolvente.
        /// </summary>
        public static Bounds2 NodeBounds(ISurface s)
        {
            var g = s as GridDem;
            if (g == null) return s.Bounds;
            return new Bounds2 { MinX = g.CellX(0), MaxX = g.CellX(g.Cols - 1), MinY = g.CellY(g.Rows - 1), MaxY = g.CellY(0) };
        }

        static Bounds2 CommonZone(ISurface a, ISurface b)
        {
            var p = NodeBounds(a); var q = NodeBounds(b);
            var z = new Bounds2
            {
                MinX = Math.Max(p.MinX, q.MinX), MaxX = Math.Min(p.MaxX, q.MaxX),
                MinY = Math.Max(p.MinY, q.MinY), MaxY = Math.Min(p.MaxY, q.MaxY)
            };
            if (!(z.MaxX > z.MinX) || !(z.MaxY > z.MinY))
                throw new VolumeException("Las superficies no tienen zona común: sus extensiones no se solapan.");
            return z;
        }

        static void CheckSurfaces(ISurface a, ISurface b)
        {
            if (a == null || b == null) throw new VolumeException("Faltan superficies: hay que indicar las dos.");
            if (ReferenceEquals(a, b) || SameFile(a, b))
                throw new VolumeException("Se ha elegido la misma superficie dos veces: hay que elegir dos superficies distintas.");
        }

        static bool SameFile(ISurface a, ISurface b)
        {
            if (string.IsNullOrEmpty(a.SourcePath) || string.IsNullOrEmpty(b.SourcePath)) return false;
            try { return string.Equals(Path.GetFullPath(a.SourcePath), Path.GetFullPath(b.SourcePath), StringComparison.OrdinalIgnoreCase); }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
        }

        /// <summary>
        /// Valida las entradas y devuelve el número de celdas del cálculo (en el muestreo, una cota superior: las celdas
        /// cuya esquina cae en la zona común). Lanza <see cref="VolumeException"/> si no se puede calcular.
        /// </summary>
        public static long CountCells(ISurface a, ISurface b, VolumeOptions options)
        {
            if (options == null) options = new VolumeOptions();
            options.Validate();
            CheckSurfaces(a, b);
            var ga = a as GridDem; var gb = b as GridDem;
            if (ga != null && gb != null && IsSameGrid(ga, gb))
            {
                CommonZone(a, b); // al menos 2 x 2 nodos
                return (long)(ga.Cols - 1) * (ga.Rows - 1);
            }
            var z = CommonZone(a, b);
            if (double.IsNaN(options.CellSize))
                throw new VolumeException("Hay que indicar la dimensión de celda: las superficies no son mallas con la misma cuadrícula.");
            double cells = CellEstimate(z, options.CellSize);
            if (cells > VolumeOptions.MaxCells)
                throw new VolumeException(string.Format(CultureInfo.InvariantCulture,
                    "La dimensión de celda es demasiado pequeña: saldrían unas {0:F0} celdas (máximo {1}). La celda mínima admisible es {2:F3} m.",
                    cells, VolumeOptions.MaxCells, MinimumCell(a, b)));
            return (long)cells;
        }

        static double CellEstimate(Bounds2 z, double cell)
            => (Math.Ceiling(z.Width / cell) + 1) * (Math.Ceiling(z.Height / cell) + 1);

        /// <summary>Dimensión de celda más pequeña (m, redondeada al milímetro por arriba) con la que no se pasa del máximo de celdas.</summary>
        public static double MinimumCell(ISurface a, ISurface b)
        {
            CheckSurfaces(a, b);
            var z = CommonZone(a, b);
            double c = Math.Ceiling(Math.Sqrt(z.Width * z.Height / VolumeOptions.MaxCells) * 1000.0) / 1000.0;
            while (CellEstimate(z, c) > VolumeOptions.MaxCells) c += 0.001;
            return c;
        }
    }
}
