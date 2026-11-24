using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Qué hacer donde el corte llega al borde de la superficie sin alcanzar la longitud pedida (spec 034a, RF-1; §43).</summary>
    public enum CrossEnds { Cut, Repeat, Interpolate }

    /// <summary>Opciones de la generación de transversales (spec 034a, RF-1).</summary>
    public sealed class CrossGenOptions
    {
        public CrossSamplerOptions Sampling = new CrossSamplerOptions();
        public double Left = 30, Right = 30;
        public CrossEnds Ends = CrossEnds.Cut;
        /// <summary>Código de los vértices de la superficie (el programa de referencia escribe «REF»).</summary>
        public string Code = "REF";
        public double? MinElevation, MaxElevation;
    }

    /// <summary>Eje + superficie → <see cref="TraDocument"/> (spec 034a, RF-1). Esqueleto de T0.2.</summary>
    public static class CrossGenerate
    {
        public static TraDocument Generate(PlanAxis axis, ISurface surface, CrossGenOptions o) { throw new NotImplementedException("034a T1.2"); }
    }
}
