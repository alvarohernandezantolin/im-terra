using System;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Comprobación de las capas de firme de una sección tipo (spec 032b1, RF-2; manual §3.3, msg 9,39).</summary>
    public static class PavementCheck
    {
        public const double Tolerance = 1e-9;

        /// <summary>
        /// Capas de cada vector: espesor positivo y finito, nombre y material sin los separadores del fichero («,», «;», «|», «=») ni saltos de línea y una suma de
        /// espesores que no supere el espesor del firme.
        /// </summary>
        /// <exception cref="ArgumentException">Una capa o un vector no es válido (con el motivo).</exception>
        public static void Validate(TypicalSection s)
        {
            if (s == null) throw new ArgumentNullException("s");
            foreach (var side in new[] { Tuple.Create("izquierda", s.Left), Tuple.Create("derecha", s.Right) })
                for (int i = 0; i < side.Item2.Count; i++)
                {
                    var v = side.Item2[i];
                    if (v.Layers.Count == 0) continue;
                    string at = " en el vector " + (i + 1) + " de la " + side.Item1;
                    foreach (var l in v.Layers)
                    {
                        if (double.IsNaN(l.Thickness) || double.IsInfinity(l.Thickness) || !(l.Thickness > 0)) throw new ArgumentException("El espesor de una capa debe ser positivo" + at + ".");
                        foreach (string t in new[] { l.Name ?? "", l.Material ?? "" })
                            if (t.IndexOfAny(new[] { ',', ';', '|', '=', '\r', '\n' }) >= 0) throw new ArgumentException("El nombre y el material de una capa no pueden tener «, ; | =»" + at + ".");
                        if (string.IsNullOrWhiteSpace(l.Material)) throw new ArgumentException("Cada capa necesita un material" + at + ".");
                    }
                    if (v.Layers.Sum(l => l.Thickness) > s.FirmThickness + Tolerance)
                        throw new ArgumentException("El espesor de firme debe de ser igual o superior al de sus capas de firme" + at + ".");
                }
        }
    }
}
