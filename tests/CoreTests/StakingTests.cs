using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 027a: bases de replanteo y replanteo por eje, por PK y por puntos. Oráculos de el programa de referencia en _pruebas\replanteo_027 (§57).
    static partial class Program
    {
        static string K027(string file) { return Pruebas25(Path.Combine("replanteo_027", file)); }

        /// <summary>T1.1 (RF-1): modelo de base, validación, duplicados y código PK/desplazamiento.</summary>
        static void TestStakeBase()
        {
            Check(StakeBase.ValidName("BR1") && StakeBase.ValidName("P1607") && StakeBase.ValidName("ABCDEFGH") && StakeBase.ValidName("a"), "nombres válidos");
            Check(!StakeBase.ValidName("") && !StakeBase.ValidName(null) && !StakeBase.ValidName("ABCDEFGHI") && !StakeBase.ValidName("A B") && !StakeBase.ValidName("A-1") && !StakeBase.ValidName("A,1"), "nombres inválidos (vacío, más de 8, espacio, signos)");
            Check(StakeBase.ValidCode("") && StakeBase.ValidCode(null) && StakeBase.ValidCode("PK100,-5") && StakeBase.ValidCode("12345678901234") && !StakeBase.ValidCode("123456789012345"), "código de hasta 14 caracteres");
            var b = new StakeBase { Name = "BR1", X = 10, Y = 20, Z = 5, Code = "PK1,0" };
            Check(b.Validate() == null && b.Scale == 1, "base válida con anamorfosis 1 por defecto");
            Check(new StakeBase { Name = "BASE_LARGA_1", X = 0, Y = 0 }.Validate() != null && new StakeBase { Name = "A", X = double.NaN, Y = 0 }.Validate() != null && new StakeBase { Name = "A", X = 0, Y = 0, Scale = 0 }.Validate() != null && new StakeBase { Name = "A", X = 0, Y = 0, Code = "123456789012345" }.Validate() != null, "bases inválidas con su mensaje");
            var list = new List<StakeBase> { b, new StakeBase { Name = "BR2", X = 30, Y = 40, Z = 0 } };
            Check(StakeBase.FindDuplicate(list, new StakeBase { Name = "br1", X = 99, Y = 99 }) != null, "mismo nombre (sin distinguir mayúsculas) es duplicado");
            Check(StakeBase.FindDuplicate(list, new StakeBase { Name = "NUEVA", X = 30.0004, Y = 40 }) != null, "mismas X, Y (a 0,5 mm) es duplicado");
            Check(StakeBase.FindDuplicate(list, new StakeBase { Name = "NUEVA", X = 30.002, Y = 40 }) == null && StakeBase.FindDuplicate(list, new StakeBase { Name = "NUEVA", X = 1, Y = 1 }) == null, "distinta posición y nombre no es duplicado");
            Check(StakeBase.FindDuplicate(list, list[0]) == null,"una base no es duplicado de sí misma");
            // código PK y desplazamiento (observado: printf %.0f, medio entero al par)
            Check(StakeCode.Format(100, -5) == "PK100,-5" && StakeCode.Format(110.5, 3) == "PK110,3" && StakeCode.Format(250.25, 10) == "PK250,10" && StakeCode.Format(507.067, -2.5) == "PK507,-2", "códigos PK100,-5, PK110,3, PK250,10 y PK507,-2 (los de el programa de referencia)");
            Check(StakeCode.Format(495.2, -5) == "PK495,-5" && StakeCode.Format(8, -5) == "PK8,-5" && StakeCode.Format(0, 0) == "PK0,0" && StakeCode.Format(111.5, 0.2) == "PK112,0" && StakeCode.Format(1, -0.2) == "PK1,0", "otros redondeos y el −0 se escribe 0");
            Check(StakeCode.Format(123456.4, -123456.4).Length <= 14 && StakeCode.Format(12345678901, 5).Length == 14, "el código nunca pasa de 14 caracteres");
        }

        /// <summary>T1.2 (RF-2): fichero de bases `.BSE` de el programa de referencia (`nombre X Y Z anamorfosis código`).</summary>
        static void TestBaseFile()
        {
            var inv = CultureInfo.InvariantCulture;
            if (Pruebas25Dir != null && File.Exists(K027("bases1.BSE")))
            {
                byte[] orig = File.ReadAllBytes(K027("bases1.BSE"));
                var warn = new List<string>();
                var bases = BaseFile.Read(K027("bases1.BSE"), warn);
                Check(bases.Count == 4 && warn.Count == 0, "bases1.BSE: 4 bases sin avisos (" + bases.Count + ", " + warn.Count + ")");
                Check(bases[0].Name == "BR1" && Math.Abs(bases[0].X - 335139.421) < 1e-9 && Math.Abs(bases[0].Y - 4084662.823) < 1e-9 && bases[0].Z == 50 && bases[0].Scale == 1 && bases[0].Code == "PK100,-5", "primera base BR1 (X, Y, Z, anamorfosis y código)");
                Check(bases[1].Z == 250.5 && bases[2].Z == 0 && bases[3].Code == "PK495,-5", "cotas y códigos de BR2, BR3 y BR4");
                string tmp = Path.Combine(Path.GetTempPath(), "bases027_" + Guid.NewGuid().ToString("N") + ".BSE");
                try
                {
                    BaseFile.Write(tmp, bases);
                    byte[] again = File.ReadAllBytes(tmp);
                    Check(again.SequenceEqual(orig), "el .BSE reescrito es idéntico byte a byte (" + again.Length + " frente a " + orig.Length + ")");
                }
                finally { try { File.Delete(tmp); } catch { } }
            }
            // formato
            string txt = BaseFile.Format(new[] { new StakeBase { Name = "A1", X = 1.23456, Y = -2.5, Z = 0.0005, Scale = 2, Code = "ESQ N" }, new StakeBase { Name = "B2", X = 100, Y = 200, Z = 3 } });
            Check(txt == "A1 1.235 -2.500 0.001 2.00000000 ESQ N\r\nB2 100.000 200.000 3.000 1.00000000\r\n", "formato: tres decimales, ocho en la anamorfosis, CRLF y sin espacio final con el código vacío");
            // lectura tolerante
            var w = new List<string>();
            var rd = BaseFile.Parse("* cabecera\r\n\r\nB1\t10,5\t20,25\t3\t1\tPK1,0\r\nB2 30 40 5\r\n; otra\r\nMALA 1 2\r\nB3 x 2 3 1\r\nNOMBRELARGO 1 2 3 1 C\r\nB4 5 6 7 0 C\r\nB5 1 2 3 1 CODIGO MUY LARGO X\r\n   B6   7   8   9   1.5   un codigo  \r\n", w);
            Check(rd.Count == 3 && rd[0].Name == "B1" && rd[0].X == 10.5 && rd[0].Y == 20.25 && rd[0].Z == 3 && rd[0].Code == "PK1,0", "tabuladores, comas decimales y comentarios");
            Check(rd[1].Name == "B2" && rd[1].Scale == 1 && rd[1].Code == "", "cuatro campos: anamorfosis 1 y código vacío");
            Check(rd[2].Name == "B6" && rd[2].Scale == 1.5 && rd[2].Code == "un codigo", "espacios sobrantes y código con espacios");
            Check(w.Count == 5 && w.Any(m => m.Contains("MALA")) && w.Any(m => m.Contains("B3")) && w.Any(m => m.Contains("NOMBRELARGO")) && w.Any(m => m.Contains("B4")) && w.Any(m => m.Contains("B5")), "cinco líneas con aviso (pocos campos, número ilegible, nombre largo, anamorfosis 0 y código largo): " + string.Join(" | ", w));
            var empty = BaseFile.Parse("", new List<string>());
            Check(empty.Count == 0, "fichero vacío: ninguna base");
            bool threw = false;
            try { BaseFile.Write(Path.Combine(Path.GetTempPath(), "x027.BSE"), new[] { new StakeBase { Name = "NOMBRE MALO", X = 1, Y = 1 } }); } catch (ArgumentException) { threw = true; }
            Check(threw, "no se escribe una base inválida");
            Check(BaseFile.Format(new StakeBase[0]) == "", "sin bases, texto vacío");
        }
    }
}
