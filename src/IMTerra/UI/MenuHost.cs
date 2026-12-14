namespace IMTerra.UI
{
    /// <summary>
    /// Menú «IM-Terra» en la barra de menús (spec 033). Esta es la versión de AutoCAD: no crea ningún menú (AutoCAD tiene la
    /// cinta y, de momento, no se pidió el menú); BricsCAD tiene la suya en <c>Platform\Completa\MenuHost.cs</c>.
    /// </summary>
    internal static class MenuHost
    {
        /// <summary>En AutoCAD no se escribe ningún <c>.cui</c> del menú.</summary>
        public static string CuiPath { get { return null; } }

        public static void Init() { }
    }
}
