using System;

namespace IMTerra.Core
{
    /// <summary>Relaciones entre Kv (o radio), tangente y flecha de un acuerdo vertical (spec 006c, RF-2).</summary>
    public static class GradeCurves
    {
        /// <summary>Tangente de un acuerdo parabólico: T = Kv·|Δi|/2.</summary>
        public static double TangentFromKv(double kv, double slopeIn, double slopeOut) { throw new NotImplementedException(); }
        /// <summary>Kv a partir de la tangente: Kv = 2T/|Δi| (0 si Δi = 0).</summary>
        public static double KvFromTangent(double tangent, double slopeIn, double slopeOut) { throw new NotImplementedException(); }
        /// <summary>Tangente de un acuerdo circular: T = R·tan(θ/2), θ = |atan(g1) − atan(g2)|.</summary>
        public static double TangentFromRadius(double radius, double slopeIn, double slopeOut) { throw new NotImplementedException(); }
        /// <summary>Radio a partir de la tangente: R = T/tan(θ/2) (0 si θ = 0).</summary>
        public static double RadiusFromTangent(double tangent, double slopeIn, double slopeOut) { throw new NotImplementedException(); }
        /// <summary>Flecha: F = T²/(2·P), con P = Kv o radio.</summary>
        public static double SagFromTangent(double tangent, double parameter) { throw new NotImplementedException(); }
        /// <summary>Tangente a partir de la flecha: T = √(2·P·F).</summary>
        public static double TangentFromSag(double sag, double parameter) { throw new NotImplementedException(); }
        /// <summary>Rellena Tangent y Sag de un vértice a partir de su Parameter y de las pendientes de los tramos adyacentes.</summary>
        public static void Refresh(GradeLine line, int index) { throw new NotImplementedException(); }
    }
}
