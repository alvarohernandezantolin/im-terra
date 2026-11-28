using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Parámetros de la cubicación de un movimiento de tierras.</summary>
    public sealed class EarthVolumeOptions
    {
        /// <summary>Por mallas (como el programa de referencia, celda de 1 m por defecto) o TIN exacto (008).</summary>
        public VolumeMethod Method = VolumeMethod.Grid;
        public double CellSize = 1.0;
        /// <summary>Factores de esponjamiento y compactación del desmonte y del terraplén.</summary>
        public double CutFactor = 1.0, FillFactor = 1.0;
        /// <summary>Espesor de tierra vegetal (m).</summary>
        public double Topsoil = 0.0;
    }

    /// <summary>Resumen de volúmenes de un movimiento de tierras (spec 043, RF-7).</summary>
    public sealed class EarthVolumeSummary
    {
        public double Cut, Fill, CutArea, FillArea, Topsoil;
        public double Net { get { return Cut - Fill; } }
        public VolumeMethod Method;
        public double CellSize;

        /// <summary>Una línea de texto para la línea de comandos.</summary>
        public string ToText()
        {
            var ci = System.Globalization.CultureInfo.CurrentCulture;
            return string.Format(ci, "Desmonte {0:N1} m³ ({1:N1} m²), terraplén {2:N1} m³ ({3:N1} m²), neto {4:N1} m³ ({5})",
                Cut, CutArea, Fill, FillArea, Net, Method == VolumeMethod.Grid ? "mallas de " + CellSize.ToString("0.###", ci) + " m" : "TIN exacto");
        }
    }

    /// <summary>Volúmenes de desmonte y terraplén de la superficie nueva frente a la de partida.</summary>
    public static class EarthVolume
    {
        /// <summary>
        /// Desmonte, terraplén y áreas entre el terreno y la superficie nueva. <paramref name="region"/> (caja o contacto) limita el cálculo
        /// a la zona que cambia: sin él se recorre toda la superficie.
        /// </summary>
        public static EarthVolumeSummary Summary(ISurface terrain, ISurface result, List<XYZ> region, EarthVolumeOptions opt)
        {
            opt = opt ?? new EarthVolumeOptions();
            var o = new VolumeOptions { Method = opt.Method, CutFactor = opt.CutFactor, FillFactor = opt.FillFactor, TopsoilThickness = opt.Topsoil };
            if (opt.Method == VolumeMethod.Grid) o.CellSize = opt.CellSize;
            if (region != null && region.Count >= 3)
            {
                var b = Bounds2.Of(region);
                double m = 2 * (opt.Method == VolumeMethod.Grid ? opt.CellSize : 1.0);
                o.Contour = new List<List<XYZ>>
                {
                    new List<XYZ>
                    {
                        new XYZ(b.MinX - m, b.MinY - m, 0), new XYZ(b.MaxX + m, b.MinY - m, 0), new XYZ(b.MaxX + m, b.MaxY + m, 0), new XYZ(b.MinX - m, b.MaxY + m, 0)
                    }
                };
            }
            var r = VolumeEngine.Compute(terrain, result, o);
            return new EarthVolumeSummary { Cut = r.Cut, Fill = r.Fill, CutArea = r.CutArea, FillArea = r.FillArea, Topsoil = r.TopsoilVolume, Method = opt.Method, CellSize = opt.CellSize };
        }
    }
}
