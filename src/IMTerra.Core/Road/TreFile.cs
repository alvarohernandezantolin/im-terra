using System;

namespace IMTerra.Core
{
    /// <summary>Lectura y escritura de ficheros de perfiles transversales esviados .TRE de el programa de referencia (spec 037a, RF-1). Esqueleto de T1.1.</summary>
    public static class TreFile
    {
        public static TraDocument Read(string path) { throw new NotImplementedException(); }
        public static TraDocument Parse(string text, string fileName) { throw new NotImplementedException(); }
        public static string ToText(TraDocument doc) { throw new NotImplementedException(); }
        public static void Write(TraDocument doc, string path, bool overwrite) { throw new NotImplementedException(); }
    }
}
