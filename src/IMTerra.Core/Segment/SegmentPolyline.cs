using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Conversión segmento ↔ polilínea 3D (spec 032a, RF-7). Esqueleto de T0.2.</summary>
    public static class SegmentPolyline
    {
        /// <summary>Vértices (x, y, z de rasante) del eje con el intervalo dado en curvas y acuerdos.</summary>
        public static List<double[]> ToVertices(RoadSegment seg, string folder, double interval) { throw new NotImplementedException("032a T5.1"); }
    }
}
