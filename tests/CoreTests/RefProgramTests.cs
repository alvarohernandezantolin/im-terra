using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static string Sha256(string s)
        {
            using (var h = SHA256.Create())
                return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(s)).Select(b => b.ToString("x2")));
        }

        /// <summary>
        /// Los valores compartidos con el programa de referencia (nombres de fichero, códigos, carpetas de instalación) no cambian:
        /// se comprueban por su huella SHA-256 para no escribirlos aquí.
        /// </summary>
        static void TestRefProgram()
        {
            var expected = new[]
            {
                Tuple.Create("Code", RefProgram.Code, "15b1a3cf77d320570360563d6507fd690389a5b0ca15ec66e0fe63598a6f834f"),
                Tuple.Create("CodeLower", RefProgram.CodeLower, "213336d76410c85ef961667b580690879c4ee9f8e73fdd248904c13a80213590"),
                Tuple.Create("Vendor", RefProgram.Vendor, "b0f06df80b81af1479265480b225ffa71bc4bf1f9347e30425bbaf27fd97ef22"),
                Tuple.Create("Product25", RefProgram.Product25, "d8471ed9d1af061b0dea29813f6e824eed31f57828a4f845088605db099f7e03"),
                Tuple.Create("BdcFile", RefProgram.BdcFile, "975bbf9f68dd6729417b971ab9236e172399eff3c953aee5906dcd5fcacf997b"),
                Tuple.Create("MaterialsFile", RefProgram.MaterialsFile, "9116b830f7c59d528ce1ca27b34927fd8145fc62ef12ce08c96bee0b87cf7802"),
                Tuple.Create("ProjectRoot", RefProgram.ProjectRoot, "9d74575cf232002c2244f707991fd1000ef35069457cee24a57cd70a6e870ae7"),
                Tuple.Create("RotFormat", RefProgram.RotFormat, "22c70b0bc137f8a85fbd3141c1eca08e8885d019bf14497cd89ef7303d7192f7"),
                Tuple.Create("ShortLower", RefProgram.ShortLower, "00645195b93272275b50a6c935a23fb62e3e793e8476e83414fed0fcdfee8b41"),
                Tuple.Create("CodeTitle", RefProgram.CodeTitle, "9050ccc7602c511ca8a2222226acfd475e33e879f35fd2d6ffc0952ebd8497ef"),
                Tuple.Create("ShortUpper", RefProgram.ShortUpper, "2e9430507b92dee11e1a03bc534f67001d8347f4e61294e45739515670af6467"),
                Tuple.Create("FullName", RefProgram.FullName, "7125dced6015c173dfea8cb8a8f40f2e719f9ec01f82b2f843446042f506de07"),
                Tuple.Create("InstallX86", RefProgram.InstallX86, "4f69b453ff3ed472a2195045b2a1bc0121b1cd2a1a513eccdee32a4550a0f87b"),
                Tuple.Create("Install", RefProgram.Install, "5c8c2cdaa19f437fc8355ccba872ed5e7f72329a614942253d559419fc421fc1"),
                Tuple.Create("Expand", RefProgram.Expand("a {T} b {M} c {TM} d"), "97453dfdf183423acd89aeb64e406becd9a62fd491f37d993fd7c5eae92b650d"),
            };
            foreach (var e in expected)
                Check(Sha256(e.Item2) == e.Item3, "RefProgram." + e.Item1 + ": la huella no coincide (el valor ha cambiado)");
            Check(RefProgram.Expand(null) == null && RefProgram.Expand("sin marcas") == "sin marcas", "Expand sin marcas no cambia el texto");
        }
    }
}
