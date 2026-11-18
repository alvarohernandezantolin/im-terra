using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Constitución, principio 2 y spec 012 RF-2: el núcleo es un ensamblado sin ninguna referencia de CAD.</summary>
        static void TestArchitecture()
        {
            var asm = typeof(GeomUtil).Assembly;
            Check(asm.GetName().Name == "IMTerra.Core", "ensamblado del núcleo: " + asm.GetName().Name);
            string[] cad = { "acmgd", "acdbmgd", "accoremgd", "AdWindows", "AcCui", "Autodesk", "ZwManaged", "ZwDatabaseMgd", "ZwCoreMgd", "Zw", "BrxMgd", "TD_Mgd", "Teigha", "Bricscad", "Td_" };
            var refs = asm.GetReferencedAssemblies().Select(a => a.Name).ToList();
            var bad = refs.Where(n => cad.Any(c => n.StartsWith(c, StringComparison.OrdinalIgnoreCase))).ToList();
            Check(bad.Count == 0, "el núcleo referencia ensamblados de CAD: " + string.Join(", ", bad) + " (todas: " + string.Join(", ", refs) + ")");
            var ns = asm.GetTypes().Where(t => !t.Name.StartsWith("<") && !string.IsNullOrEmpty(t.Namespace)).Select(t => t.Namespace).Distinct().ToList();
            Check(ns.All(n => n == "IMTerra.Core"), "espacios de nombres inesperados: " + string.Join(", ", ns.Where(n => n != "IMTerra.Core")));
        }

        static void TestMiniJson()
        {
            string json = "{\"a\":1,\"b\":\"x\\ny\\u00e9\\\"z\",\"c\":[1,2.5,\"z\",{\"k\":null}],\"d\":true,\"e\":false,\"f\":{},\"g\":[] }";
            var d = MiniJson.ParseObject(json);
            Check((double)d["a"] == 1 && (string)d["b"] == "x\nyé\"z" && ((object[])d["c"]).Length == 4 && (bool)d["d"] && !(bool)d["e"], "valores básicos: " + d["b"]);
            var c = (object[])d["c"];
            Check((double)c[1] == 2.5 && (string)c[2] == "z" && ((Dictionary<string, object>)c[3])["k"] == null, "arreglos y anidados");
            Check(((Dictionary<string, object>)d["f"]).Count == 0 && ((object[])d["g"]).Length == 0, "objeto y arreglo vacíos");
            Check((double)MiniJson.ParseObject("\uFEFF{\"n\":-1.5e2}")["n"] == -150, "BOM y exponente");
            foreach (var bad in new[] { "", "{", "{\"a\" 1}", "{\"a\":1,}", "[1 2]", "{\"a\":\"x}", "{\"a\":tru}", "{} {}", "\"\\q\"" })
            {
                bool failed = false;
                try { MiniJson.Parse(bad); } catch (InvalidDataException) { failed = true; }
                Check(failed, "debería rechazar: " + bad);
            }
        }
    }
}
