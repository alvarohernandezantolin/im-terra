using System;

namespace IMTerra.Core
{
    /// <summary>Cota y pendiente de la rasante en un PK (spec 006c, RF-3).</summary>
    public static class GradeQuery
    {
        /// <summary>Cota de la rasante en el PK; NaN fuera de [StartPk, EndPk].</summary>
        public static double ElevationAt(GradeLine line, double pk) { throw new NotImplementedException(); }
        /// <summary>Pendiente (tanto por uno) en el PK; NaN fuera del rango.</summary>
        public static double SlopeAt(GradeLine line, double pk) { throw new NotImplementedException(); }
    }
}
