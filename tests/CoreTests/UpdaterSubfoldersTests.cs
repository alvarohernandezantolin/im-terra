using System.IO;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>
        /// Paquete nuevo con Contents\2025 y Contents\2027 instalado con el actualizador sobre uno antiguo (sólo Contents), y luego
        /// otra vez con la DLL de Contents\2025 cargada, como en un AutoCAD 2025-2026 que se actualiza (spec 013, RF-6).
        /// </summary>
        static void TestUpdaterSubfolders()
        {
            string dir = Path.Combine(_out, "upd_sub");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            string bundle = Path.Combine(dir, "IMTerra.bundle");
            string contents = Path.Combine(bundle, "Contents");
            Directory.CreateDirectory(Path.Combine(contents, "Resources"));
            File.WriteAllText(Path.Combine(bundle, "PackageContents.xml"), "<v021/>");
            File.WriteAllText(Path.Combine(contents, "IMTerra.dll"), "CLASICA-021");
            File.WriteAllText(Path.Combine(contents, "actualizacion.json"), "{}");

            string zip1 = Path.Combine(dir, "IMTerra-0.3.0.zip");
            MakeZip(zip1,
                ("IMTerra.bundle/PackageContents.xml", "<v030/>"),
                ("IMTerra.bundle/Contents/IMTerra.dll", "CLASICA-030"),
                ("IMTerra.bundle/Contents/actualizacion.json", "{}"),
                ("IMTerra.bundle/Contents/2025/IMTerra.dll", "NET8-030"),
                ("IMTerra.bundle/Contents/2025/IMTerra.Core.dll", "CORE8-030"),
                ("IMTerra.bundle/Contents/2027/IMTerra.dll", "NET10-030"));
            var r1 = Updater.InstallZip(zip1, bundle);
            Check(r1.Skipped == 0 && r1.RenamedInUse == 0, "instalación sobre la 0.2.1 sin omitidos: " + string.Join("; ", r1.Messages));
            Check(File.ReadAllText(Path.Combine(contents, "IMTerra.dll")) == "CLASICA-030"
                && File.ReadAllText(Path.Combine(contents, "2025", "IMTerra.dll")) == "NET8-030"
                && File.ReadAllText(Path.Combine(contents, "2025", "IMTerra.Core.dll")) == "CORE8-030"
                && File.ReadAllText(Path.Combine(contents, "2027", "IMTerra.dll")) == "NET10-030", "se crean Contents\\2025 y Contents\\2027 con sus DLL");
            Check(File.ReadAllText(Path.Combine(bundle, "PackageContents.xml")) == "<v030/>", "PackageContents.xml nuevo");
            Check(PackagePaths.FindBundle(Path.Combine(contents, "2025")) == bundle, "la DLL de Contents\\2025 encuentra su paquete para la próxima actualización");

            // Siguiente versión con la DLL de 2025 cargada (no se puede sobrescribir, sí renombrar)
            string zip2 = Path.Combine(dir, "IMTerra-0.3.1.zip");
            MakeZip(zip2,
                ("IMTerra.bundle/PackageContents.xml", "<v031/>"),
                ("IMTerra.bundle/Contents/IMTerra.dll", "CLASICA-030"),
                ("IMTerra.bundle/Contents/2025/IMTerra.dll", "NET8-031"),
                ("IMTerra.bundle/Contents/2027/IMTerra.dll", "NET10-031"));
            string loaded = Path.Combine(contents, "2025", "IMTerra.dll");
            using (new FileStream(loaded, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                var r2 = Updater.InstallZip(zip2, bundle);
                Check(r2.RenamedInUse == 1 && r2.Skipped == 0 && r2.RestartNeeded, "DLL de 2025 en uso: renombrada " + r2.RenamedInUse + ", omitidas " + r2.Skipped);
                Check(File.ReadAllText(loaded) == "NET8-031" && File.ReadAllText(Path.Combine(contents, "2027", "IMTerra.dll")) == "NET10-031", "DLL nuevas en las subcarpetas");
                Check(Directory.GetFiles(Path.Combine(contents, "2025"), "IMTerra.dll.old*").Length == 1, "la anterior queda como .old en Contents\\2025");
            }
            Check(Updater.CleanOld(bundle) == 1 && Directory.GetFiles(bundle, "*.old*", SearchOption.AllDirectories).Length == 0, "la limpieza quita el .old de la subcarpeta");
            Check(Directory.GetFiles(bundle, "*.new", SearchOption.AllDirectories).Length == 0, "sin restos .new");
        }
    }
}
