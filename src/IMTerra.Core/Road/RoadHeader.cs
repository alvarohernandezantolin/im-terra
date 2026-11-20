using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Cabecera <c>*ruta</c> de los ficheros .LON y .TRA: de 0 a 2 líneas con la ruta del eje y la de la superficie. Se conserva el
    /// texto bruto (para reescribir los mismos bytes) y se ofrecen las rutas decodificadas; la ruta del eje se distingue por la
    /// extensión .EJE, porque una cabecera puede traer solo una de las dos.
    /// </summary>
    internal static class RoadHeader
    {
        static bool IsEje(string headerLine)
        {
            return RoadText.DecodePath(headerLine).EndsWith(".EJE", StringComparison.OrdinalIgnoreCase);
        }

        public static string GetEjePath(IList<string> header)
        {
            foreach (string h in header) if (IsEje(h)) return RoadText.DecodePath(h);
            return null;
        }

        public static string GetSurfacePath(IList<string> header)
        {
            foreach (string h in header) if (!IsEje(h)) return RoadText.DecodePath(h);
            return null;
        }

        /// <summary>El eje va siempre antes que la superficie; si ya hay una línea del eje se reemplaza, si no se inserta la primera.</summary>
        public static void SetEjePath(IList<string> header, string path)
        {
            string line = "*" + RoadText.EncodePath(path, false);
            for (int i = 0; i < header.Count; i++) if (IsEje(header[i])) { header[i] = line; return; }
            header.Insert(0, line);
        }

        public static void SetSurfacePath(IList<string> header, string path)
        {
            string line = "*" + RoadText.EncodePath(path, true);
            for (int i = 0; i < header.Count; i++) if (!IsEje(header[i])) { header[i] = line; return; }
            header.Add(line);
        }
    }
}
