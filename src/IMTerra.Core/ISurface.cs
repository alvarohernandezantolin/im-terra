using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Superficie consultable: triangulación (TIN) o malla regular (MDE / GeoTIFF / ASC).
    /// </summary>
    public interface ISurface
    {
        string Name { get; }
        string SourcePath { get; }
        Bounds2 Bounds { get; }
        double MinZ { get; }
        double MaxZ { get; }

        /// <summary>Cota interpolada en (x, y). Falso si el punto queda fuera de la superficie.</summary>
        bool TryGetZ(double x, double y, out double z);

        /// <summary>
        /// Añade a <paramref name="ts"/> los parámetros (0..1) del segmento donde la superficie
        /// cambia de pendiente (aristas de triángulos o bordes de celda).
        /// </summary>
        void AddBreaks(double x1, double y1, double x2, double y2, List<double> ts);

        /// <summary>Curvas de nivel de cota <paramref name="level"/> como polilíneas abiertas o cerradas.</summary>
        List<List<XYZ>> Contour(double level);

        string Describe();
    }
}
