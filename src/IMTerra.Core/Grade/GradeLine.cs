using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Rasante: lista de vértices con PK crecientes (spec 006c, RF-1).</summary>
    public sealed class GradeLine
    {
        public string Name = "";
        public readonly List<GradeVertex> Vertices = new List<GradeVertex>();

        public double StartPk { get { return Vertices.Count == 0 ? 0 : Vertices[0].Pk; } }
        public double EndPk { get { return Vertices.Count == 0 ? 0 : Vertices[Vertices.Count - 1].Pk; } }

        /// <summary>Pendiente (tanto por uno) del tramo recto entre el vértice i y el i+1.</summary>
        public double SegmentSlope(int i)
        {
            var a = Vertices[i]; var b = Vertices[i + 1];
            double dx = b.Pk - a.Pk;
            return dx == 0 ? 0 : (b.Elevation - a.Elevation) / dx;
        }

        /// <summary>Pendiente de entrada del vértice i (la del tramo anterior); 0 en el primero.</summary>
        public double SlopeIn(int i) { return i <= 0 ? 0 : SegmentSlope(i - 1); }
        /// <summary>Pendiente de salida del vértice i (la del tramo siguiente); 0 en el último.</summary>
        public double SlopeOut(int i) { return i >= Vertices.Count - 1 ? 0 : SegmentSlope(i); }

        /// <summary>PK del punto de tangencia de entrada del acuerdo del vértice i (el PK del vértice si no hay acuerdo).</summary>
        public double CurveStart(int i) { var v = Vertices[i]; return v.Curve == GradeCurve.None ? v.Pk : v.Pk - v.Tangent; }
        /// <summary>PK del punto de tangencia de salida (simétrico: PK + tangente de entrada, como el listado de el programa de referencia).</summary>
        public double CurveEnd(int i) { var v = Vertices[i]; return v.Curve == GradeCurve.None ? v.Pk : v.Pk + v.Tangent; }

        public GradeLine Clone()
        {
            var g = new GradeLine { Name = Name };
            foreach (var v in Vertices) g.Vertices.Add(v.Clone());
            return g;
        }
    }
}
