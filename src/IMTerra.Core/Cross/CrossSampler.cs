using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Opciones del muestreo de PK de los transversales (spec 034a, RF-1).</summary>
    public sealed class CrossSamplerOptions
    {
        public double PkStart, PkEnd;
        /// <summary>Intervalo en recta (m); 0 = sin intervalo.</summary>
        public double Interval = 2;
        /// <summary>Intervalo dentro de las curvas y clotoides (m); 0 = el mismo que en recta.</summary>
        public double CurveInterval = 2;
        /// <summary>Añade los límites de cada elemento del eje.</summary>
        public bool Singular = true;
        /// <summary>PK concretos (fichero de distancias); pueden ser null.</summary>
        public IList<double> Distances;
    }

    /// <summary>
    /// PK de los cortes (spec 034a, RF-1). Regla deducida de el programa de referencia (<c>Funciones_probadas.md</c> §43 y T0.1): PK inicial y final;
    /// en recta, PK inicial + n × intervalo; dentro de curvas, PK inicial + m × intervalo en curvas; más los límites de cada elemento del
    /// eje. La malla no se reinicia tras un punto singular. Esqueleto de T0.2.
    /// </summary>
    public static class CrossSampler
    {
        public static List<double> Stations(PlanAxis axis, CrossSamplerOptions o) { throw new NotImplementedException("034a T1.1"); }
    }
}
