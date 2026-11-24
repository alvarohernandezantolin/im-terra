using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Cabecera y fichero auxiliar de los <c>.TRA</c> (spec 034a, RF-2 y RF-3). Esqueleto de T0.2.</summary>
    public static class CrossHeader
    {
        /// <summary>Cabecera de una línea (<c>*&lt;eje&gt;</c>), como los .TRA de varias superficies (§41.1).</summary>
        public static void SetSingle(TraDocument doc, string axisName) { throw new NotImplementedException("034a T2.1"); }
    }

    /// <summary>Varias superficies o varios ejes → un <c>.TRA</c> por elemento (spec 034a, RF-3 y RF-4). Esqueleto de T0.2.</summary>
    public static class CrossMulti
    {
        /// <summary>Nombre <c>&lt;superficie&gt;_&lt;eje&gt;.TRA</c> (§41.1).</summary>
        public static string FileName(string surfaceName, string axisName) { throw new NotImplementedException("034a T2.2"); }
    }
}
