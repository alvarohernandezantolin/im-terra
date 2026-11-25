using System;

namespace IMTerra.Core
{
    /// <summary>Relaciones entre Kv (o radio), tangente y flecha de un acuerdo vertical (spec 006c, RF-2).</summary>
    public static class GradeCurves
    {
        /// <summary>Tangente de un acuerdo parabólico: T = Kv·|Δi|/2.</summary>
        public static double TangentFromKv(double kv, double slopeIn, double slopeOut)
        {
            return Math.Abs(kv) * Math.Abs(slopeOut - slopeIn) / 2;
        }

        /// <summary>Kv a partir de la tangente: Kv = 2T/|Δi| (0 si Δi = 0).</summary>
        public static double KvFromTangent(double tangent, double slopeIn, double slopeOut)
        {
            double d = Math.Abs(slopeOut - slopeIn);
            return d == 0 ? 0 : 2 * tangent / d;
        }

        static double Theta(double slopeIn, double slopeOut)
        {
            return Math.Abs(Math.Atan(slopeIn) - Math.Atan(slopeOut));
        }

        /// <summary>Tangente de un acuerdo circular: T = R·tan(θ/2), θ = |atan(g1) − atan(g2)|.</summary>
        public static double TangentFromRadius(double radius, double slopeIn, double slopeOut)
        {
            return Math.Abs(radius) * Math.Tan(Theta(slopeIn, slopeOut) / 2);
        }

        /// <summary>Radio a partir de la tangente: R = T/tan(θ/2) (0 si θ = 0).</summary>
        public static double RadiusFromTangent(double tangent, double slopeIn, double slopeOut)
        {
            double t = Math.Tan(Theta(slopeIn, slopeOut) / 2);
            return t == 0 ? 0 : tangent / t;
        }

        /// <summary>Flecha: F = T²/(2·P), con P = Kv o radio (0 si P = 0).</summary>
        public static double SagFromTangent(double tangent, double parameter)
        {
            return parameter == 0 ? 0 : tangent * tangent / (2 * Math.Abs(parameter));
        }

        /// <summary>Tangente a partir de la flecha: T = √(2·P·F).</summary>
        public static double TangentFromSag(double sag, double parameter)
        {
            return Math.Sqrt(Math.Max(0, 2 * Math.Abs(parameter) * Math.Abs(sag)));
        }

        /// <summary>Rellena Tangent y Sag de un vértice a partir de su Parameter y de las pendientes de los tramos adyacentes.
        /// Sin acuerdo (o en un extremo) deja Tangent y Sag a 0.</summary>
        public static void Refresh(GradeLine line, int index)
        {
            var v = line.Vertices[index];
            if (v.Curve == GradeCurve.None || index == 0 || index == line.Vertices.Count - 1 || v.Parameter == 0)
            {
                v.Tangent = 0; v.Sag = 0; return;
            }
            double g1 = line.SlopeIn(index), g2 = line.SlopeOut(index);
            v.Tangent = v.Curve == GradeCurve.Circular ? TangentFromRadius(v.Parameter, g1, g2) : TangentFromKv(v.Parameter, g1, g2);
            v.Sag = SagFromTangent(v.Tangent, v.Parameter);
        }
    }
}
