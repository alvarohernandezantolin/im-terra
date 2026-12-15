using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static string BlkTemp(string name)
        {
            string d = Path.Combine(_out, "blk_" + name + "_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(d);
            return d;
        }

        static string BlkFile(string root, string rel)
        {
            string f = Path.Combine(root, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllText(f, "dwg");
            return f;
        }

        /// <summary>Spec 010, RF-11: dónde se busca el <c>.dwg</c> de un bloque (carpeta del usuario y bloques de referencia).</summary>
        static void TestBlockLocator()
        {
            // Subcarpetas, mayúsculas y nombres con espacios
            string user = BlkTemp("user");
            string arbol = BlkFile(user, @"Planta\Vegetacion\Arbol.dwg");
            string senal = BlkFile(user, @"Planta\Señales\R_301_Speed Limit 70.dwg");
            Check(BlockLocator.FindDwg("Arbol", new[] { user }) == arbol, "bloque en una subcarpeta");
            Check(BlockLocator.FindDwg("ARBOL", new[] { user }) == arbol, "sin distinguir mayúsculas");
            Check(BlockLocator.FindDwg("R_301_Speed Limit 70", new[] { user }) == senal, "nombre con espacios y carpeta con tilde");
            Check(BlockLocator.FindDwg("NoExiste", new[] { user }) == null, "bloque que no está");

            // La primera carpeta que lo tenga gana; las que no existen o son nulas se ignoran
            string otra = BlkTemp("otra");
            string arbol2 = BlkFile(otra, "Arbol.dwg");
            Check(BlockLocator.FindDwg("Arbol", new[] { otra, user }) == arbol2 && BlockLocator.FindDwg("Arbol", new[] { user, otra }) == arbol, "orden de las carpetas");
            Check(BlockLocator.FindDwg("Arbol", new[] { null, "", Path.Combine(user, "no_hay"), user }) == arbol, "carpetas nulas o inexistentes");
            Check(BlockLocator.FindDwg("Arbol", null) == null && BlockLocator.FindDwg(null, new[] { user }) == null && BlockLocator.FindDwg("", new[] { user }) == null && BlockLocator.FindDwg("  ", new[] { user }) == null, "entradas vacías");

            // Nombres que no pueden ser un fichero o que intentan salir de la carpeta
            Check(BlockLocator.FindDwg("A*", new[] { user }) == null && BlockLocator.FindDwg("Ar?ol", new[] { user }) == null, "los comodines no son nombres de bloque");
            Check(BlockLocator.FindDwg(@"..\Arbol", new[] { Path.Combine(user, "Planta") }) == null && BlockLocator.FindDwg("Planta/Vegetacion/Arbol", new[] { user }) == null, "rutas relativas no válidas");

            // Con dos coincidencias en la misma carpeta: la primera por orden alfabético de ruta (resultado estable)
            string rep = BlkTemp("rep");
            string a = BlkFile(rep, @"B\Poste.dwg"), b = BlkFile(rep, @"A\Poste.dwg");
            Check(BlockLocator.FindDwg("Poste", new[] { rep }) == b, "coincidencias repetidas: la primera por orden alfabético");

            // Carpetas candidatas: la del usuario y las de referencia (Bloques\<idioma>\Planta antes que Bloques\<idioma> y Bloques)
            string inst = BlkTemp("inst");
            string cfg = Path.Combine(inst, RefProgram.Product25, "Config");
            Directory.CreateDirectory(cfg);
            string pEs = Path.Combine(inst, RefProgram.Product25, "Bloques", "es", "Planta");
            string pEn = Path.Combine(inst, RefProgram.Product25, "Bloques", "en");
            Directory.CreateDirectory(pEs); Directory.CreateDirectory(pEn);
            var f = BlockLocator.Folders(user, new[] { cfg }, new[] { "es", "en", "pt" });
            Check(f.Count == 4 && f[0] == user && f[1] == pEs && f[2] == pEn && f[3] == Path.Combine(inst, RefProgram.Product25, "Bloques"), "carpetas candidatas: " + string.Join(" | ", f.Select(x => x.Replace(inst, "<inst>").Replace(user, "<user>"))));
            f = BlockLocator.Folders("", new[] { cfg, cfg }, new[] { "es" });
            Check(f.Count == 2 && f[0] == pEs, "sin carpeta de usuario y sin repetidos: " + f.Count);
            Check(BlockLocator.Folders(null, null, null).Count == 0 && BlockLocator.Folders(Path.Combine(user, "no_hay"), new string[0], new string[0]).Count == 0, "sin carpetas");
        }
    }
}
