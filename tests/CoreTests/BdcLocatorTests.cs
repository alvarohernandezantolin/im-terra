using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static string LocTemp(string name)
        {
            string d = Path.Combine(_out, "bdcloc_" + name + "_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(d);
            return d;
        }

        static string LocBdc(string root, string lang, string fileName, string firstCode)
        {
            string dir = Path.Combine(root, lang, "Puntos");
            Directory.CreateDirectory(dir);
            string f = Path.Combine(dir, fileName);
            File.WriteAllText(f, firstCode + "\t  1\tL\tCAPA\t  7\tContinuous\t-3.000\t \t \t \t1.000\t1.000\t1.000\r\n");
            return f;
        }

        /// <summary>Spec 010, RF-2: dónde se busca la BDC (ruta configurada, instalación de referencia, ejemplo propio).</summary>
        static void TestBdcLocator()
        {
            string[] langs = { "es", "en" };

            // 1. La ruta configurada que existe manda sobre todo lo demás
            string root = LocTemp("raiz"), app = LocTemp("app");
            string propia = Path.Combine(LocTemp("propia"), "Mia.bdc");
            File.WriteAllText(propia, "X\t1\tL\tC\t1\tContinuous\r\n");
            LocBdc(root, "es", RefProgram.BdcFile, RefProgram.ShortUpper);
            var r = BdcLocator.Resolve(propia, new[] { root }, langs, app);
            Check(r.Source == BdcSource.Configured && r.Path == propia && !r.Created && r.Warnings.Count == 0 && r.Error == null, "ruta configurada: " + r.Source + " " + r.Path);
            Check(!File.Exists(Path.Combine(app, BdcLocator.SampleFileName)), "no se crea el ejemplo si hay otra BDC");

            // 2. Ruta configurada que no existe: se avisa y se busca la de referencia
            string noExiste = Path.Combine(root, "no_existe.bdc");
            r = BdcLocator.Resolve(noExiste, new[] { root }, langs, app);
            Check(r.Source == BdcSource.RefInstall && r.Path == Path.Combine(root, "es", "Puntos", RefProgram.BdcFile), "instalación de referencia tras ruta inexistente: " + r.Source + " " + r.Path);
            Check(r.Warnings.Count == 1 && r.Warnings[0].Contains(noExiste), "aviso de la ruta que no existe: " + string.Join(" | ", r.Warnings));

            // 3. Sin ruta configurada (vacía o nula): primera raíz que la tenga, y el idioma por orden
            string raiz1 = LocTemp("r1"), raiz2 = LocTemp("r2");
            LocBdc(raiz2, "en", RefProgram.BdcFile, "EN");
            LocBdc(raiz2, "es", RefProgram.BdcFile, "ES");
            r = BdcLocator.Resolve("", new[] { raiz1, raiz2 }, langs, app);
            Check(r.Source == BdcSource.RefInstall && r.Path.StartsWith(raiz2) && r.Path.Contains(Path.DirectorySeparatorChar + "es" + Path.DirectorySeparatorChar), "primera raíz con BDC e idioma es: " + r.Path);
            r = BdcLocator.Resolve(null, new[] { raiz2 }, new[] { "en", "es" }, app);
            Check(r.Path.Contains(Path.DirectorySeparatorChar + "en" + Path.DirectorySeparatorChar), "el orden de idiomas manda: " + r.Path);
            Check(r.Warnings.Count == 0, "sin ruta configurada no hay aviso");

            // 4. El nombre del fichero no distingue mayúsculas (en pt y br)
            string raiz3 = LocTemp("r3");
            string pt = LocBdc(raiz3, "pt", RefProgram.CodeTitle + ".bdc", "PT");
            r = BdcLocator.Resolve("", new[] { raiz3 }, new[] { "pt" }, app);
            Check(r.Source == BdcSource.RefInstall && string.Equals(r.Path, pt, StringComparison.OrdinalIgnoreCase), "el fichero con el nombre en otra capitalización se encuentra: " + r.Path);

            // 5. Sin nada: se crea la BDC de ejemplo propia, que se lee sin avisos
            string vacia = LocTemp("vacia"), app2 = Path.Combine(LocTemp("appdata"), "IMTerra");
            r = BdcLocator.Resolve("", new[] { vacia }, langs, app2);
            string ejemplo = Path.Combine(app2, BdcLocator.SampleFileName);
            Check(r.Source == BdcSource.Sample && r.Created && r.Path == ejemplo && File.Exists(ejemplo) && r.Error == null, "ejemplo creado: " + r.Source + " " + r.Path + " " + r.Error);
            var bdc = BdcFile.Read(ejemplo);
            Check(bdc.Issues.Count == 0 && bdc.Entries.Count >= 8, "el ejemplo se lee sin avisos: " + bdc.Entries.Count + " filas, " + bdc.Issues.Count + " avisos");
            Check(bdc.Entries.Any(e => e.Kind == CodeKind.Line) && bdc.Entries.Any(e => e.Kind == CodeKind.Block), "el ejemplo tiene líneas y bloques");
            Check(bdc.Entries.Any(e => e.HasWildcard), "el ejemplo muestra un comodín");
            Check(bdc.Entries.Select(e => e.Code.ToUpperInvariant()).Distinct().Count() == bdc.Entries.Count, "códigos distintos");
            Check(bdc.Entries.All(e => e.Layer.Length > 0 && e.Color >= 1 && e.Color <= 255), "capas y colores");
            byte[] b = File.ReadAllBytes(ejemplo);
            Check(!(b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB), "sin BOM");

            // 6. Segunda vez: no se vuelve a crear ni se pisa lo que el usuario edite
            File.AppendAllText(ejemplo, "MIO\t  1\tL\tMIO\t  3\tContinuous\t-3.000\t \t \t \t1.000\t1.000\t1.000\r\n");
            string antes = File.ReadAllText(ejemplo);
            r = BdcLocator.Resolve("", new[] { vacia }, langs, app2);
            Check(r.Source == BdcSource.Sample && !r.Created && r.Path == ejemplo && File.ReadAllText(ejemplo) == antes, "el ejemplo editado se respeta");
            Check(BdcFile.Read(ejemplo).Entries.Any(e => e.Code == "MIO"), "se lee la fila añadida");

            // 7. Raíz inexistente o nula, lista vacía de raíces e idiomas vacíos
            r = BdcLocator.Resolve("", new string[] { null, Path.Combine(vacia, "no_hay") }, null, app2);
            Check(r.Source == BdcSource.Sample && r.Error == null, "raíces inexistentes: se usa el ejemplo");
            r = BdcLocator.Resolve("", null, langs, app2);
            Check(r.Source == BdcSource.Sample, "sin raíces: se usa el ejemplo");

            // 8. No se puede crear el ejemplo (la carpeta cuelga de un fichero): sin excepción, con el motivo
            string fichero = Path.Combine(LocTemp("bloqueo"), "soy_un_fichero");
            File.WriteAllText(fichero, "x");
            r = BdcLocator.Resolve("", new string[0], langs, Path.Combine(fichero, "IMTerra"));
            Check(r.Source == BdcSource.None && r.Path == null && !string.IsNullOrEmpty(r.Error), "error al crear el ejemplo: " + r.Source + " / " + r.Error);
            r = BdcLocator.Resolve("", new string[0], langs, null);
            Check(r.Source == BdcSource.None && !string.IsNullOrEmpty(r.Error), "sin carpeta de datos: " + r.Error);

            // 9. Ayudantes por defecto
            var idiomas = BdcLocator.DefaultLanguages();
            Check(idiomas.Count >= 4 && idiomas[0] == "es" && idiomas.Contains("en") && idiomas.Contains("pt") && idiomas.Contains("br") && idiomas.Distinct().Count() == idiomas.Count, "idiomas por defecto: " + string.Join(",", idiomas));
            foreach (string raizDef in BdcLocator.DefaultRefRoots())
                Check(raizDef.EndsWith("Config", StringComparison.OrdinalIgnoreCase), "raíz por defecto: " + raizDef);
        }
    }
}
