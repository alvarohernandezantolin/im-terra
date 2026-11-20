using System;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>
    /// Colores del mapa de volúmenes (como el programa de referencia, medido en Funciones_probadas.md §19.8): la diferencia absoluta de cada celda
    /// se reparte en cinco clases iguales entre 0 y el máximo de su tipo, y cada clase tiene un color ACI.
    /// </summary>
    public static class VolumePalette
    {
        public const int Classes = 5;

        /// <summary>Colores ACI por defecto de las cinco clases del desmonte y del terraplén (los de el programa de referencia).</summary>
        public static readonly short[] DefaultCut = { 254, 254, 161, 173, 5 };
        public static readonly short[] DefaultFill = { 41, 42, 42, 44, 34 };

        /// <summary>Clase (0 a 4) de una diferencia absoluta con el máximo de su tipo; la última clase incluye el máximo.</summary>
        public static int ClassOf(double absDelta, double max)
        {
            if (!(max > 0) || !(absDelta > 0)) return 0;
            int k = (int)Math.Floor(absDelta / (max / Classes));
            return k < 0 ? 0 : (k >= Classes ? Classes - 1 : k);
        }

        /// <summary>
        /// Rótulos de la leyenda: «mín - máx» con dos decimales para cada clase. el programa de referencia redondea en dos pasos (a tres decimales y
        /// luego a dos): con el máximo 7,2409 de terraplén el límite 4,3445 se rotula 4.35 y no 4.34.
        /// </summary>
        public static string[] Ranges(double max)
        {
            var r = new string[Classes];
            for (int k = 0; k < Classes; k++)
                r[k] = Label(max * k / Classes) + " - " + Label(max * (k + 1) / Classes);
            return r;
        }

        static string Label(double v)
            => Math.Round(Math.Round(v, 3, MidpointRounding.AwayFromZero), 2, MidpointRounding.AwayFromZero).ToString("F2", CultureInfo.InvariantCulture);
    }
}
