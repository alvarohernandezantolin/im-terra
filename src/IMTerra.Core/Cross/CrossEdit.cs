using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Ediciones de un <c>.TRA</c> como funciones puras (spec 034a, RF-5 y RF-6). Esqueleto de T0.2.</summary>
    public static class CrossEdit
    {
        /// <summary>Nuevo PK inicial: suma la diferencia a todos los PK (RF-5; §42.1).</summary>
        public static TraDocument ShiftPk(TraDocument doc, double newStartPk) { throw new NotImplementedException("034a T3.1"); }
        public static TraDocument ShiftAxis(TraDocument doc, double delta) { throw new NotImplementedException("034a T3.1"); }
        public static TraDocument ShiftElevation(TraDocument doc, double delta) { throw new NotImplementedException("034a T3.1"); }
        /// <summary>Invierte el sentido de avance y/o el de las distancias (RF-5; §42.2).</summary>
        public static TraDocument Invert(TraDocument doc, bool reverseAdvance, bool reverseDistances) { throw new NotImplementedException("034a T3.2"); }
        /// <summary>Prolonga los cortes hasta una distancia (RF-5; §42.4).</summary>
        public static TraDocument Extend(TraDocument doc, double distance, bool left, bool right, bool slope, double pkStart, double pkEnd) { throw new NotImplementedException("034a T3.3"); }
        /// <summary>Filtro por distancia mínima entre vértices (RF-5; §42.3).</summary>
        public static TraDocument ThinByDistance(TraDocument doc, double minSpacing) { throw new NotImplementedException("034a T4.1"); }
        /// <summary>Simplificación por regresión (Douglas-Peucker con franja vertical) (RF-5).</summary>
        public static TraDocument ThinByRegression(TraDocument doc, double tolerance) { throw new NotImplementedException("034a T4.2"); }
        public static TraDocument FilterByPk(TraDocument doc, IList<double> pks, double tolerance) { throw new NotImplementedException("034a T4.3"); }
    }
}
