namespace IMTerra.Cad
{
    /// <summary>
    /// Lo que cambia de un CAD a otro al insertar una nube de puntos (spec 055, RF-12 y D-7). Esta versión es la de AutoCAD:
    /// <c>-POINTCLOUDATTACH</c> solo admite ficheros de ReCap (<c>.rcp</c>, <c>.rcs</c>); un LAS/LAZ hay que convertirlo antes con ReCap.
    /// BricsCAD la sustituye en <c>Platform/Completa</c> (ver <c>deploy/hosts/generar-fuentes.ps1</c>).
    /// </summary>
    internal static class PointCloudHost
    {
        /// <summary>Nombre del CAD para los mensajes.</summary>
        public const string CadName = "AutoCAD";

        /// <summary>Extensiones (sin punto, en minúsculas) que la orden del CAD admite.</summary>
        public static readonly string[] Extensions = { "rcp", "rcs" };

        /// <summary>Aviso para una extensión que este CAD no admite.</summary>
        public const string Unsupported = "AutoCAD solo inserta nubes de ReCap (.rcp, .rcs): convierta antes el fichero con Autodesk ReCap.";

        /// <summary>Texto que se manda a la línea de órdenes para enlazar la nube (las demás preguntas quedan para el usuario).</summary>
        public static string Command(string path) { return "_.-POINTCLOUDATTACH \"" + path + "\"\n"; }
    }
}
