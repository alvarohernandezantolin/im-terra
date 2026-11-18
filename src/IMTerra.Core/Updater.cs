using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Una versión publicada: dónde está el paquete y cómo comprobarlo.</summary>
    public sealed class UpdateInfo
    {
        public Version Version;
        public string Notes = "";
        public string Date = "";
        /// <summary>Ruta del .zip (origen en carpeta) o URL de descarga (GitHub).</summary>
        public string Location;
        public string Sha256;
        /// <summary>Descarga por la API de GitHub (repositorio privado): necesita token y Accept: application/octet-stream.</summary>
        public bool ViaApi;
        public string FileName;
    }

    public sealed class InstallResult
    {
        public int Files, Replaced, RenamedInUse, Skipped;
        public readonly List<string> Messages = new List<string>();
        /// <summary>Algún fichero cargado en AutoCAD se ha renombrado: la nueva versión se carga al reiniciar.</summary>
        public bool RestartNeeded => RenamedInUse > 0 || Replaced > 0;
    }

    /// <summary>
    /// Comprobación e instalación de nuevas versiones de IM-Terra, sin dependencias de AutoCAD.
    /// Origen de las versiones (una sola cadena):
    ///   * una carpeta (local o de red) con latest.json y los paquetes IMTerra-x.y.z.zip; o
    ///   * "github:propietario/repositorio": la última release publicada en GitHub (con IMTERRA_GITHUB_TOKEN si es privado).
    /// El paquete es un .zip con la carpeta IMTerra.bundle/, que se copia sobre el paquete instalado. Los ficheros que
    /// AutoCAD tiene cargados no se pueden sobrescribir pero sí renombrar, así que se renombra el viejo y se pone el nuevo:
    /// la nueva versión se carga la próxima vez que se abra AutoCAD.
    /// </summary>
    public static class Updater
    {
        public const string GitHubPrefix = "github:";
        public const string BundleFolder = "IMTerra.bundle";
        public const string PackagePrefix = "IMTerra-";

        // ------------------------------------------------------------------ Versiones

        /// <summary>"v0.2.0", "0.2", "0.2.1-beta" → Version. null si no se entiende.</summary>
        public static Version ParseVersion(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim().TrimStart('v', 'V');
            int cut = s.IndexOfAny(new[] { '-', '+', ' ' });
            if (cut >= 0) s = s.Substring(0, cut);
            if (!Version.TryParse(s, out var v)) return null;
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
        }

        public static bool IsNewer(Version available, Version installed) => available != null && installed != null && available > installed;

        // ------------------------------------------------------------------ Lectura de los índices

        static Dictionary<string, object> Obj(string json) => MiniJson.ParseObject(json);

        static string Str(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;

        /// <summary>latest.json de una carpeta de publicación: {"version","file","sha256","notes","date"}.</summary>
        public static UpdateInfo ParseLatestJson(string json, string folder)
        {
            var d = Obj(json);
            var ver = ParseVersion(Str(d, "version")) ?? throw new InvalidDataException("latest.json no tiene una versión válida.");
            string file = Str(d, "file") ?? PackagePrefix + ver.ToString(3) + ".zip";
            if (file.IndexOfAny(new[] { '\\', '/' }) >= 0 || file.Contains("..")) throw new InvalidDataException("latest.json: nombre de paquete no válido.");
            return new UpdateInfo
            {
                Version = ver,
                Notes = Str(d, "notes") ?? "",
                Date = Str(d, "date") ?? "",
                Sha256 = Str(d, "sha256"),
                FileName = file,
                Location = Path.Combine(folder, file)
            };
        }

        /// <summary>Respuesta de GET /repos/{propietario}/{repo}/releases/latest.</summary>
        public static UpdateInfo ParseGitHubRelease(string json, bool viaApi)
        {
            var d = Obj(json);
            var ver = ParseVersion(Str(d, "tag_name")) ?? throw new InvalidDataException("La release no tiene una etiqueta de versión válida (v0.2.0).");
            var asset = (d.TryGetValue("assets", out var a) ? a as object[] : null)?
                .OfType<Dictionary<string, object>>()
                .FirstOrDefault(x => (Str(x, "name") ?? "").StartsWith(PackagePrefix, StringComparison.OrdinalIgnoreCase)
                                     && (Str(x, "name") ?? "").EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
            if (asset == null) throw new InvalidDataException("La release " + Str(d, "tag_name") + " no tiene un fichero " + PackagePrefix + "x.y.z.zip.");
            string digest = Str(asset, "digest");
            return new UpdateInfo
            {
                Version = ver,
                Notes = Str(d, "body") ?? "",
                Date = (Str(d, "published_at") ?? "").Split('T')[0],
                FileName = Str(asset, "name"),
                ViaApi = viaApi,
                Location = viaApi ? Str(asset, "url") : Str(asset, "browser_download_url"),
                Sha256 = digest != null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest.Substring(7) : null
            };
        }

        // ------------------------------------------------------------------ Comprobación y descarga

        static string GitHubRepo(string source) => source.Substring(GitHubPrefix.Length).Trim().Trim('/');

        static HttpWebRequest Request(string url, string token, int timeoutMs, string accept)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "IM-Terra-updater";
            req.Accept = accept;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            if (!string.IsNullOrEmpty(token)) req.Headers["Authorization"] = "Bearer " + token;
            return req;
        }

        /// <summary>
        /// Última versión publicada en el origen, o null si no hay (o no se puede llegar a él: <paramref name="error"/>
        /// explica por qué). Nunca lanza.
        /// </summary>
        public static UpdateInfo Check(string source, string token, int timeoutMs, out string error)
        {
            error = null;
            try
            {
                source = (source ?? "").Trim();
                if (source.Length == 0) { error = "No hay origen de actualizaciones configurado."; return null; }
                if (source.StartsWith(GitHubPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string repo = GitHubRepo(source);
                    if (repo.Split('/').Length != 2) { error = "Origen GitHub no válido (use github:propietario/repositorio): " + source; return null; }
                    try
                    {
                        using (var resp = Request("https://api.github.com/repos/" + repo + "/releases/latest", token, timeoutMs, "application/vnd.github+json").GetResponse())
                        using (var rd = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                            return ParseGitHubRelease(rd.ReadToEnd(), !string.IsNullOrEmpty(token));
                    }
                    catch (WebException ex) when (ex.Response is HttpWebResponse hr && hr.StatusCode == HttpStatusCode.NotFound)
                    {
                        error = string.IsNullOrEmpty(token)
                            ? "GitHub no encuentra el repositorio o aún no tiene ninguna release. Si es privado hace falta la variable de entorno IMTERRA_GITHUB_TOKEN."
                            : "GitHub no encuentra el repositorio o no tiene ninguna release publicada.";
                        return null;
                    }
                }
                string json = Path.Combine(source, "latest.json");
                if (!File.Exists(json)) { error = "No se encuentra " + json + " (¿está accesible la carpeta?)."; return null; }
                return ParseLatestJson(File.ReadAllText(json, Encoding.UTF8), source);
            }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        public static string Sha256Of(string path)
        {
            using (var fs = File.OpenRead(path))
            using (var h = SHA256.Create())
                return string.Concat(h.ComputeHash(fs).Select(b => b.ToString("x2")));
        }

        /// <summary>Deja el paquete en <paramref name="dir"/> (copiándolo o descargándolo) y comprueba su huella si la hay.</summary>
        public static string Fetch(UpdateInfo u, string token, string dir, int timeoutMs)
        {
            Directory.CreateDirectory(dir);
            string dest = Path.Combine(dir, u.FileName ?? PackagePrefix + u.Version.ToString(3) + ".zip");
            if (File.Exists(dest)) File.Delete(dest);
            if (u.Location.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                // El tiempo de espera es por lectura: la descarga completa puede tardar más
                var req = Request(u.Location, u.ViaApi ? token : null, timeoutMs, u.ViaApi ? "application/octet-stream" : "*/*");
                using (var resp = req.GetResponse())
                using (var s = resp.GetResponseStream())
                using (var o = File.Create(dest))
                    s.CopyTo(o);
            }
            else File.Copy(u.Location, dest, true);
            if (!string.IsNullOrEmpty(u.Sha256) && !string.Equals(Sha256Of(dest), u.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(dest);
                throw new InvalidDataException("La huella SHA-256 del paquete descargado no coincide: se descarta.");
            }
            return dest;
        }

        // ------------------------------------------------------------------ Instalación

        static string FullDir(string dir) => Path.GetFullPath(dir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;

        /// <summary>
        /// Copia el contenido de IMTerra.bundle/ del paquete sobre <paramref name="bundleDir"/>. Cada fichero se escribe
        /// primero a un .new y luego sustituye al actual (renombrando éste a .oldAAAAMMDDhhmmss si está en uso).
        /// PackageContents.xml va el último, así una instalación interrumpida no anuncia la versión nueva.
        /// </summary>
        public static InstallResult InstallZip(string zipPath, string bundleDir)
        {
            var res = new InstallResult();
            string root = FullDir(bundleDir);
            string stamp = DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                string pre = BundleFolder + "/";
                var entries = zip.Entries
                    .Select(e => new { Entry = e, Name = e.FullName.Replace('\\', '/') })
                    .Where(e => e.Name.StartsWith(pre, StringComparison.OrdinalIgnoreCase) && !e.Name.EndsWith("/"))
                    .ToList();
                if (entries.Count == 0) throw new InvalidDataException("El paquete no contiene la carpeta " + BundleFolder + ".");
                var ordered = entries.OrderBy(e => string.Equals(e.Name, pre + "PackageContents.xml", StringComparison.OrdinalIgnoreCase) ? 1 : 0).ToList();
                foreach (var e in ordered)
                {
                    string rel = e.Name.Substring(pre.Length);
                    string dest = Path.GetFullPath(Path.Combine(bundleDir, rel.Replace('/', Path.DirectorySeparatorChar)));
                    // Protección frente a rutas "../" dentro del zip
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Ruta no permitida en el paquete: " + e.Name);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    string tmp = dest + ".new";
                    e.Entry.ExtractToFile(tmp, true);
                    res.Files++;
                    if (File.Exists(dest))
                    {
                        if (FilesEqual(tmp, dest)) { File.Delete(tmp); continue; }
                        try { File.Copy(tmp, dest, true); File.Delete(tmp); res.Replaced++; continue; }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                        // En uso (AutoCAD lo tiene cargado): se puede renombrar aunque no sobrescribir
                        try
                        {
                            File.Move(dest, dest + ".old" + stamp);
                            File.Move(tmp, dest);
                            res.RenamedInUse++;
                        }
                        catch (Exception ex)
                        {
                            try { File.Delete(tmp); } catch { }
                            res.Skipped++;
                            res.Messages.Add("No se pudo sustituir " + rel + " (" + ex.Message + "): se mantiene la actual.");
                        }
                    }
                    else { File.Move(tmp, dest); res.Replaced++; }
                }
            }
            return res;
        }

        static bool FilesEqual(string a, string b)
        {
            try
            {
                var fa = new FileInfo(a); var fb = new FileInfo(b);
                return fa.Length == fb.Length && Sha256Of(a) == Sha256Of(b);
            }
            catch { return false; }
        }

        /// <summary>Borra los .old de actualizaciones anteriores (los que sigan en uso se quedan para la próxima).</summary>
        public static int CleanOld(string bundleDir)
        {
            int n = 0;
            try
            {
                foreach (var f in Directory.EnumerateFiles(bundleDir, "*", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(f);
                    if (name.IndexOf(".old", StringComparison.OrdinalIgnoreCase) < 0 && !name.EndsWith(".new", StringComparison.OrdinalIgnoreCase)) continue;
                    try { File.Delete(f); n++; } catch { }
                }
            }
            catch { }
            return n;
        }
    }
}
