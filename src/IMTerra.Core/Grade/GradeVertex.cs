using System;

namespace IMTerra.Core
{
    /// <summary>Tipo de acuerdo vertical de un vértice de la rasante.</summary>
    public enum GradeCurve { None, Parabolic, Circular }

    /// <summary>Vértice de la rasante (punto de intersección de las alineaciones rectas) con su acuerdo vertical (spec 006c, RF-1).</summary>
    public sealed class GradeVertex
    {
        /// <summary>PK del vértice (m).</summary>
        public double Pk;
        /// <summary>Cota del vértice, sobre las alineaciones rectas (m).</summary>
        public double Elevation;
        public GradeCurve Curve = GradeCurve.None;
        /// <summary>Kv (parabólico) o radio (circular); 0 sin acuerdo.</summary>
        public double Parameter;
        /// <summary>Tangente (m): distancia horizontal del vértice al punto de tangencia.</summary>
        public double Tangent;
        /// <summary>Flecha (m).</summary>
        public double Sag;
        /// <summary>Acuerdo asimétrico: la rama de salida tiene su propio Kv y tangente (el listado de el programa de referencia las ignora al evaluar).</summary>
        public bool HasExit;
        public double ExitParameter;
        public double ExitTangent;

        public GradeVertex() { }
        public GradeVertex(double pk, double elevation) { Pk = pk; Elevation = elevation; }

        public GradeVertex Clone() { return (GradeVertex)MemberwiseClone(); }
    }

    /// <summary>Aviso de una comprobación de rasante, con el PK y el valor que lo provoca.</summary>
    public sealed class GradeIssue
    {
        public readonly double Pk;
        public readonly double Value;
        public readonly string Message;
        public GradeIssue(double pk, double value, string message) { Pk = pk; Value = value; Message = message; }
        public override string ToString() { return Message; }
    }
}
