using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Recálculo de un eje desde sus alineaciones tipadas (spec 006d, RF-5 y RF-6).</summary>
    public static class AlignmentSolver
    {
        /// <summary>Elementos (rectas, arcos y clotoides) que resultan de las alineaciones, con el PK inicial dado.</summary>
        /// <exception cref="ArgumentException">Una alineación no se puede calcular (mensaje con su número y el texto de el programa de referencia).</exception>
        public static PlanAxis Solve(IList<AxisAlignment> alignments, double startPk) { throw new NotImplementedException(); }
    }
}
