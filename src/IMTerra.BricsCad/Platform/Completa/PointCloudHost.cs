namespace IMTerra.Cad
{
    /// <summary>
    /// Inserción de una nube de puntos en BricsCAD (spec 055, RF-12 y D-7): <c>-POINTCLOUDATTACH</c> (licencia Pro) admite E57, PTX,
    /// PTS, LAS/LAZ y HSPC (tabla de formatos de el programa de referencia, Puntos.md) y prepara su caché (<c>.rcp</c>/<c>.rcs</c>) junto al fichero
    /// (Funciones_probadas §71). Sustituye a <c>src/IMTerra/Cad/PointCloudHost.cs</c>.
    /// </summary>
    internal static class PointCloudHost
    {
        public const string CadName = "BricsCAD";

        public static readonly string[] Extensions = { "e57", "las", "laz", "pts", "ptx", "hspc" };

        public const string Unsupported = "BricsCAD inserta nubes E57, PTX, PTS, LAS, LAZ y HSPC.";

        public static string Command(string path) { return "_.-POINTCLOUDATTACH \"" + path + "\"\n"; }
    }
}
