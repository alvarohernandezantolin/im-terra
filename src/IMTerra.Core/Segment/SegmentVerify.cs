using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    public enum SegmentState { NoGenerado, GeneradoSinErrores, GeneradoConAvisos }

    public sealed class SegmentIssue
    {
        public bool IsError;
        public double PkStart, PkEnd;
        public string Code, Text;
    }

    /// <summary>Verificación del segmento (spec 032a, RF-5). Esqueleto de T0.2.</summary>
    public static class SegmentVerify
    {
        public static SegmentState Check(RoadSegment seg, string folder, List<SegmentIssue> issues) { throw new NotImplementedException("032a T3.1"); }
    }
}
