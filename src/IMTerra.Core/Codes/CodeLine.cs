using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Vértice de una línea dibujada por códigos. <see cref="Bulge"/> es la curvatura del tramo que empieza en él (0 = recto).</summary>
    public class CodeVertex
    {
        public double X, Y, Z, Bulge;
        /// <summary>Sufijo que llevaba el punto (para los arcos); <see cref="SuffixKind.None"/> sin sufijos.</summary>
        public SuffixKind Mark;
        public string PointName = "";
    }

    /// <summary>Línea resultante de agrupar los puntos de un mismo código (spec 010).</summary>
    public class CodeLine
    {
        public CodeEntry Entry;
        /// <summary>Código real del grupo (por ejemplo <c>EJE1</c> para una fila <c>EJE*</c>).</summary>
        public string Code = "";
        public string Prefix = "";
        public List<CodeVertex> Vertices = new List<CodeVertex>();
        public bool Closed;
        /// <summary>Verdadero si todos los vértices tienen la misma Z: se dibuja como polilínea con elevación; si no, como polilínea 3D.</summary>
        public bool ConstantZ { get; internal set; }
        /// <summary>Número de tramos de arco generados en la línea (cada arco son dos tramos).</summary>
        public int ArcSegments;

        internal void UpdateConstantZ()
        {
            ConstantZ = true;
            for (int i = 1; i < Vertices.Count; i++)
                if (Math.Abs(Vertices[i].Z - Vertices[0].Z) > 1e-9) { ConstantZ = false; break; }
        }
    }
}
