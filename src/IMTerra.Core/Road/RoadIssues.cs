using System;

namespace IMTerra.Core
{
    /// <summary>
    /// Aviso al leer un fichero del vial (línea que no encaja en ninguna estructura conocida, variante rara...). No impide seguir
    /// leyendo: el contenido afectado se conserva tal cual (spec 020, RF-12).
    /// </summary>
    public sealed class RoadIssue
    {
        /// <summary>Ruta o nombre del fichero; null si se leyó desde un texto.</summary>
        public readonly string File;
        /// <summary>Número de línea (empieza en 1); 0 si el aviso afecta al fichero entero.</summary>
        public readonly int Line;
        public readonly string Message;

        public RoadIssue(string file, int line, string message)
        {
            File = file; Line = line; Message = message;
        }

        public override string ToString() { return RoadText.Where(File, Line) + ": " + Message; }
    }

    /// <summary>
    /// Error de estructura al leer (deriva de <see cref="FormatException"/>: <c>InvalidDataException</c> está sellada) un fichero del vial (fichero vacío o truncado, valor no numérico donde se espera un número...).
    /// Lleva el nombre del fichero y la línea; no se entregan datos parciales (spec 020, RF-13).
    /// </summary>
    public sealed class RoadFormatException : FormatException
    {
        public readonly string FileName;
        public readonly int Line;

        public RoadFormatException(string file, int line, string message)
            : base(RoadText.Where(file, line) + ": " + message)
        {
            FileName = file; Line = line;
        }
    }
}
