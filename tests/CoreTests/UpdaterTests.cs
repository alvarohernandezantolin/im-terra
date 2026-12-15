using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static void MakeZip(string path, params (string name, string content)[] files)
        {
            if (File.Exists(path)) File.Delete(path);
            using (var z = ZipFile.Open(path, ZipArchiveMode.Create))
                foreach (var f in files)
                {
                    var e = z.CreateEntry(f.name);
                    using (var s = e.Open()) { var b = Encoding.UTF8.GetBytes(f.content); s.Write(b, 0, b.Length); }
                }
        }

        static void TestUpdater()
        {
            // Versiones
            Check(Updater.ParseVersion("v0.2.0").ToString() == "0.2.0.0" && Updater.ParseVersion("0.2").ToString() == "0.2.0.0"
                && Updater.ParseVersion("1.4.3-beta").ToString() == "1.4.3.0" && Updater.ParseVersion("x") == null && Updater.ParseVersion("") == null, "lectura de versiones");
            Check(Updater.IsNewer(Updater.ParseVersion("0.10.0"), Updater.ParseVersion("0.9.5")) && !Updater.IsNewer(Updater.ParseVersion("0.2.0"), Updater.ParseVersion("0.2")), "comparación numérica (0.10 > 0.9)");

            // Índices
            var li = Updater.ParseLatestJson("{\"version\":\"0.3.1\",\"file\":\"IMTerra-0.3.1.zip\",\"sha256\":\"ab\",\"notes\":\"Novedades\\nlinea 2\",\"date\":\"2026-11-02\"}", @"C:\pub");
            Check(li.Version.ToString(3) == "0.3.1" && li.Location == Path.Combine(@"C:\pub", "IMTerra-0.3.1.zip") && li.Notes.Contains("linea 2") && li.Sha256 == "ab", "latest.json");
            bool bad = false;
            try { Updater.ParseLatestJson("{\"version\":\"0.3.1\",\"file\":\"..\\\\x.zip\"}", @"C:\pub"); } catch (InvalidDataException) { bad = true; }
            Check(bad, "latest.json con ruta de paquete sospechosa se rechaza");
            string gh = "{\"tag_name\":\"v0.4.0\",\"body\":\"Cambios\",\"published_at\":\"2026-11-03T10:00:00Z\",\"assets\":[" +
                "{\"name\":\"otro.txt\",\"url\":\"u0\",\"browser_download_url\":\"b0\"}," +
                "{\"name\":\"IMTerra-0.4.0.zip\",\"url\":\"https://api.github.com/a/1\",\"browser_download_url\":\"https://github.com/o/r/releases/download/v0.4.0/IMTerra-0.4.0.zip\",\"digest\":\"sha256:AABB\"}]}";
            var g1 = Updater.ParseGitHubRelease(gh, false);
            var g2 = Updater.ParseGitHubRelease(gh, true);
            Check(g1.Version.ToString(3) == "0.4.0" && g1.Location.Contains("releases/download") && g2.Location == "https://api.github.com/a/1" && g2.ViaApi
                && g1.Sha256 == "AABB" && g1.Date == "2026-11-03" && g1.FileName == "IMTerra-0.4.0.zip", "release de GitHub (pública y por API)");

            // Origen en carpeta de red: comprobar, descargar y verificar huella
            string pub = Path.Combine(_out, "upd_pub"), work = Path.Combine(_out, "upd_work");
            foreach (var d in new[] { pub, work }) { if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d); }
            string zip = Path.Combine(pub, "IMTerra-0.3.0.zip");
            MakeZip(zip,
                ("IMTerra.bundle/PackageContents.xml", "<new/>"),
                ("IMTerra.bundle/Contents/IMTerra.dll", "NUEVA"),
                ("IMTerra.bundle/Contents/Resources/font.ttf", "F"),
                ("LEEME.txt", "no va al bundle"));
            File.WriteAllText(Path.Combine(pub, "latest.json"), "{\"version\":\"0.3.0\",\"file\":\"IMTerra-0.3.0.zip\",\"sha256\":\"" + Updater.Sha256Of(zip) + "\"}");
            var u = Updater.Check(pub, null, 1000, out string err);
            Check(u != null && u.Version.ToString(3) == "0.3.0" && err == null, "origen en carpeta: " + err);
            Check(Updater.Check(Path.Combine(_out, "no_existe"), null, 1000, out err) == null && err != null, "carpeta inaccesible: sin versión y con motivo");
            Check(Updater.Check("", null, 1000, out err) == null && Updater.Check("github:malformado", null, 1000, out err) == null && err != null, "origen vacío o mal formado");
            string fetched = Updater.Fetch(u, null, work, 1000);
            Check(File.Exists(fetched), "descarga (copia) del paquete");
            u.Sha256 = "00";
            bool rejected = false;
            try { Updater.Fetch(u, null, work, 1000); } catch (InvalidDataException) { rejected = true; }
            Check(rejected && !File.Exists(Path.Combine(work, "IMTerra-0.3.0.zip")), "huella incorrecta: paquete descartado");

            // Instalación sobre un paquete existente con un .dll CARGADO (no se puede sobrescribir, sí renombrar)
            string bundle = Path.Combine(_out, "upd_bundle", "IMTerra.bundle");
            if (Directory.Exists(Path.GetDirectoryName(bundle))) Directory.Delete(Path.GetDirectoryName(bundle), true);
            Directory.CreateDirectory(Path.Combine(bundle, "Contents"));
            File.WriteAllText(Path.Combine(bundle, "PackageContents.xml"), "<old/>");
            // Un .dll abierto como lo tiene AutoCAD al cargarlo: se puede leer y renombrar, no escribir. Se simula abriéndolo sin
            // permitir escritura (vale en .NET Framework, .NET 8 y .NET 10; en .NET 8+ Assembly.LoadFrom de una copia de un
            // ensamblado ya cargado devuelve el cargado y no bloquea la copia).
            string lib = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BitMiracle.LibTiff.NET.dll");
            string locked = Path.Combine(bundle, "Contents", "IMTerra.dll");
            File.Copy(lib, locked);
            var hold = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            bool cannotOverwrite = false;
            try { File.Copy(Path.Combine(work, "x"), locked, true); } catch { cannotOverwrite = true; }
            Check(cannotOverwrite, "(el .dll cargado no se puede sobrescribir)");
            var r = Updater.InstallZip(zip, bundle);
            Check(r.RenamedInUse == 1 && r.Skipped == 0 && r.RestartNeeded, "instalación con .dll en uso: renombrado " + r.RenamedInUse + ", omitidos " + r.Skipped + " " + string.Join("; ", r.Messages));
            Check(File.ReadAllText(locked) == "NUEVA" && File.ReadAllText(Path.Combine(bundle, "PackageContents.xml")) == "<new/>"
                && File.ReadAllText(Path.Combine(bundle, "Contents", "Resources", "font.ttf")) == "F" && !File.Exists(Path.Combine(bundle, "LEEME.txt")), "ficheros nuevos puestos, y sólo los de IMTerra.bundle");
            Check(Directory.GetFiles(Path.Combine(bundle, "Contents"), "IMTerra.dll.old*").Length == 1, "el .dll anterior queda como .old");
            Check(Directory.GetFiles(bundle, "*.new", SearchOption.AllDirectories).Length == 0, "sin restos .new");
            var again = Updater.InstallZip(zip, bundle);
            Check(again.Replaced == 0 && again.RenamedInUse == 0, "repetir la instalación no cambia nada");
            Check(Updater.CleanOld(bundle) <= 1, "limpieza de .old (el cargado puede quedarse)");
            hold.Dispose();

            // Zip con rutas «../»: nada se escribe fuera del paquete
            string evil = Path.Combine(_out, "upd_evil.zip");
            MakeZip(evil, ("IMTerra.bundle/../evil.txt", "x"), ("IMTerra.bundle/Contents/ok.txt", "y"));
            bool blocked = false;
            try { Updater.InstallZip(evil, bundle); } catch (InvalidDataException) { blocked = true; }
            Check(blocked && !File.Exists(Path.Combine(Path.GetDirectoryName(bundle), "evil.txt")), "zip con ../ rechazado");
            MakeZip(evil, ("otra/cosa.txt", "x"));
            blocked = false;
            try { Updater.InstallZip(evil, bundle); } catch (InvalidDataException) { blocked = true; }
            Check(blocked, "zip sin IMTerra.bundle rechazado");
        }
    }
}
