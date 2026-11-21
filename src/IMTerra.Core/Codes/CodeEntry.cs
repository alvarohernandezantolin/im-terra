using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Tipo de una fila de la BDC de el programa de referencia (columna 3): <c>P</c> bloque de un punto, <c>L</c> línea, <c>2</c> y <c>3</c> bloque de 2 y 3 puntos.</summary>
    public enum CodeKind { Block, Line, Block2, Block3, Unknown }

    /// <summary>Una fila de la base de datos de códigos (BDC) de el programa de referencia (spec 010, RF-1). Sin referencias de CAD.</summary>
    public class CodeEntry
    {
        /// <summary>Código tal como está en el fichero; admite <c>?</c> y <c>*</c> como comodines.</summary>
        public string Code = "";
        /// <summary>Nivel de punto de la fila (columna 2). Se lee y conserva; el dibujo no lo usa.</summary>
        public int Level;
        public CodeKind Kind;
        public string Layer = "";
        /// <summary>Índice de color CAD de la capa (columna 5).</summary>
        public int Color;
        /// <summary>Nombre del bloque en planta (tipos P, 2 y 3) o tipo de línea (tipo L).</summary>
        public string Element = "";
        /// <summary>Columna 7 (<c>-3.000</c> en todos los ejemplos; significado sin confirmar).</summary>
        public double Thickness;
        /// <summary>Columna 8: bloque de alzado (<c>-</c> o vacío = ninguno).</summary>
        public string ElevationBlock = "";
        /// <summary>Columna 9: objeto 3D (<c>-</c> o vacío = ninguno).</summary>
        public string Object3D = "";
        public string Description = "";
        /// <summary>Factores de escala de planta, alzado y 3D (columnas finales); 1 si la fila no los trae.</summary>
        public double ScalePlan = 1, ScaleElevation = 1, Scale3D = 1;
        /// <summary>Número de línea (desde 1) en el fichero.</summary>
        public int Line;

        public bool HasWildcard => Code.IndexOfAny(new[] { '*', '?' }) >= 0;
    }

    /// <summary>Fila de la BDC que no se pudo leer del todo.</summary>
    public class BdcIssue
    {
        public int Line;
        public string Text = "";
        public override string ToString() => "línea " + Line + ": " + Text;
    }

    /// <summary>Contenido leído de una BDC: las filas válidas, en el orden del fichero, y los avisos.</summary>
    public class BdcResult
    {
        public List<CodeEntry> Entries = new List<CodeEntry>();
        public List<BdcIssue> Issues = new List<BdcIssue>();
    }
}
