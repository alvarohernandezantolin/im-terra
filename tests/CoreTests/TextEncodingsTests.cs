using System.Linq;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>
        /// Página de códigos 1252 (ANSI de Windows en castellano) en todos los entornos: en .NET 8 y .NET 10 (AutoCAD 2025-2027)
        /// no está disponible si no se registra su proveedor (spec 013, RF-8).
        /// </summary>
        static void TestTextEncodings()
        {
            Encoding ansi = TextEncodings.Ansi;
            Check(ansi.CodePage == 1252, "TextEncodings.Ansi es la página de códigos 1252 (es " + ansi.CodePage + ")");
            byte[] b = ansi.GetBytes("ñº€");
            Check(b.SequenceEqual(new byte[] { 0xF1, 0xBA, 0x80 }), "«ñº€» en 1252 da F1 BA 80 (da " + string.Join(" ", b.Select(x => x.ToString("X2"))) + ")");
            Check(ansi.GetString(new byte[] { 0xF1, 0xBA, 0x80 }) == "ñº€", "F1 BA 80 en 1252 da «ñº€»");
            TextEncodings.Register();
            Check(Encoding.GetEncoding(1252).CodePage == 1252, "tras Register, Encoding.GetEncoding(1252) funciona en cualquier entorno");
        }
    }
}
