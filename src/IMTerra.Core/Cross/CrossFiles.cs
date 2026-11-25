using System;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>
    /// Lectura de un fichero de transversales por su extensión (spec 037a, RF-10): <c>.TRE</c> (esviados) con <see cref="TreFile"/> y cualquier otra
    /// (normalmente <c>.TRA</c>) con <see cref="TraFile"/>. Así los comandos de listar y dibujar sirven para los dos.
    /// </summary>
    public static class CrossFiles
    {
        /// <summary>True si la extensión es <c>.TRE</c> (sin distinguir mayúsculas).</summary>
        public static bool IsSkewFile(string path)
        {
            return !string.IsNullOrEmpty(path) && string.Equals(Path.GetExtension(path.Trim()), ".TRE", StringComparison.OrdinalIgnoreCase);
        }

        public static TraDocument Read(string path)
        {
            return IsSkewFile(path) ? TreFile.Read(path) : TraFile.Read(path);
        }
    }
}
