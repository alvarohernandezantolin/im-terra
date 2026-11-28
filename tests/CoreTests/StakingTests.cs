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
    }
}
