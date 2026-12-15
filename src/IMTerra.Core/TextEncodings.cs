using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Codificaciones de texto de los ficheros que IM-Terra lee y escribe (capa de compatibilidad, spec 013, RF-8).
    /// La página de códigos 1252 (ANSI de Windows en castellano) viene con .NET Framework, pero en .NET 8 y .NET 10
    /// (AutoCAD 2025-2027, BricsCAD V26) hay que registrar antes el proveedor de páginas de códigos. Úsese siempre
    /// <see cref="Ansi"/> en lugar de <c>Encoding.GetEncoding(1252)</c>.
    /// </summary>
    public static class TextEncodings
    {
        static readonly object _lock = new object();
        static bool _registered;

        /// <summary>Hace que <c>Encoding.GetEncoding</c> admita las páginas de códigos de Windows en cualquier entorno. Se puede llamar varias veces.</summary>
        public static void Register()
        {
            lock (_lock)
            {
                if (_registered) return;
#if NETCOREAPP
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#endif
                _registered = true;
            }
        }

        /// <summary>Página de códigos 1252 (ANSI de Windows en castellano).</summary>
        public static Encoding Ansi
        {
            get { Register(); return Encoding.GetEncoding(1252); }
        }
    }
}
