using System.IO;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>
        /// Rutas del paquete instalado con la DLL en Contents (AutoCAD 2018-2024) o en una subcarpeta de Contents
        /// (Contents\2025, Contents\2027): carpeta .bundle, actualizacion.json y Resources (spec 013, RF-4 y RF-6).
        /// </summary>
        static void TestPackagePaths()
        {
            string root = Path.Combine(_out, "paquete_rutas");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string bundle = Path.Combine(root, "ApplicationPlugins", "IMTerra.bundle");
            string contents = Path.Combine(bundle, "Contents");
            string c2025 = Path.Combine(contents, "2025");
            string c2027 = Path.Combine(contents, "2027");
            string dev = Path.Combine(root, "src", "IMTerra", "bin", "Release");
            foreach (var d in new[] { c2025, c2027, Path.Combine(contents, "Resources"), dev }) Directory.CreateDirectory(d);
            File.WriteAllText(Path.Combine(contents, "actualizacion.json"), "{}");
            File.WriteAllText(Path.Combine(contents, "Resources", "font-gis.ttf"), "F");
            File.WriteAllText(Path.Combine(bundle, "fuera.json"), "{}");

            Check(PackagePaths.FindBundle(contents) == bundle, "DLL en Contents: paquete encontrado (como hasta ahora)");
            Check(PackagePaths.FindBundle(c2025) == bundle, "DLL en Contents\\2025: paquete encontrado");
            Check(PackagePaths.FindBundle(c2027) == bundle, "DLL en Contents\\2027: paquete encontrado");
            Check(PackagePaths.FindBundle(dev) == null, "compilación de desarrollo (bin\\Release): sin paquete");
            Check(PackagePaths.FindBundle(Path.Combine(root, "no-existe")) == null, "carpeta inexistente: sin paquete");

            string json = Path.Combine(contents, "actualizacion.json");
            Check(PackagePaths.FindUp(contents, "actualizacion.json") == json, "actualizacion.json junto a la DLL de Contents");
            Check(PackagePaths.FindUp(c2027, "actualizacion.json") == json, "actualizacion.json de Contents desde Contents\\2027");
            Check(PackagePaths.FindUp(c2025, Path.Combine("Resources", "font-gis.ttf")) == Path.Combine(contents, "Resources", "font-gis.ttf"), "Resources de Contents desde Contents\\2025");
            Check(PackagePaths.FindUp(c2025, "fuera.json") == null, "no se busca fuera de Contents (ni en la carpeta .bundle)");
            File.WriteAllText(Path.Combine(c2025, "actualizacion.json"), "{\"propio\":1}");
            Check(PackagePaths.FindUp(c2025, "actualizacion.json") == Path.Combine(c2025, "actualizacion.json"), "el de la carpeta de la DLL tiene preferencia");
            File.WriteAllText(Path.Combine(dev, "actualizacion.json"), "{}");
            Check(PackagePaths.FindUp(dev, "actualizacion.json") == Path.Combine(dev, "actualizacion.json"), "desarrollo: sólo la carpeta de la DLL");
            Check(PackagePaths.FindUp(dev, "src") == null, "desarrollo: no sube de la carpeta de la DLL");
        }
    }
}
