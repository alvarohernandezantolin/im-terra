using System;

namespace IMTerra.Core
{
    /// <summary>Lectura y escritura de ficheros de roturas (spec 051, T-7): ANSI o UTF-8 al leer, ANSI (Latin-1) y CRLF al escribir.</summary>
    public static class RotFiles
    {
        /// <summary>El texto de un fichero en UTF-8 (con o sin BOM) o en ANSI.</summary>
        public static string ReadText(string path)
        {
            return RoadText.DecodeText(RoadText.ReadAllText(path)).TrimStart('﻿');
        }

        /// <summary>Escribe el texto en ANSI (Latin-1) de forma atómica; un carácter que no cabe lanza <see cref="ArgumentException"/> sin tocar el fichero.</summary>
        public static void WriteText(string path, string text)
        {
            RoadText.WriteNew(path, text, true);
        }
    }
}
