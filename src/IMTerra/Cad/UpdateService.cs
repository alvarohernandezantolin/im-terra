using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Cad.UpdateCommands))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Búsqueda de nuevas versiones al cargar IM-Terra (en segundo plano, sin retrasar el arranque de AutoCAD) y su
    /// instalación sobre el paquete instalado. La lógica de ficheros está en <see cref="Updater"/>.
    /// </summary>
    public static class UpdateService
    {
        const int CheckTimeoutMs = 6000, DownloadTimeoutMs = 30000;

        static volatile int _state; // 0 buscando, 1 hay versión nueva, 2 nada que ofrecer
        static UpdateInfo _found;
        static string _checkError;

        public static Version Installed => Assembly.GetExecutingAssembly().GetName().Version;

        static string ContentsDir => Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        /// <summary>Carpeta IMTerra.bundle desde la que se ha cargado el complemento, o null si se carga de otro sitio (compilación de desarrollo).</summary>
        public static string BundleDir()
        {
            try
            {
                var parent = Directory.GetParent(ContentsDir);
                return parent != null && parent.Name.EndsWith(".bundle", StringComparison.OrdinalIgnoreCase) ? parent.FullName : null;
            }
            catch { return null; }
        }

        /// <summary>Origen configurado por el usuario o, si no hay, el que lleva el paquete en Contents\actualizacion.json.</summary>
        public static string Source(UpdateOptions o)
        {
            if (!string.IsNullOrWhiteSpace(o.Source)) return o.Source.Trim();
            try
            {
                string f = Path.Combine(ContentsDir, "actualizacion.json");
                if (File.Exists(f))
                {
                    var d = MiniJson.ParseObject(File.ReadAllText(f));
                    if (d != null && d.TryGetValue("source", out var s) && s != null) return Convert.ToString(s).Trim();
                }
            }
            catch { }
            return "";
        }

        static string Token => Environment.GetEnvironmentVariable("IMTERRA_GITHUB_TOKEN");

        // ------------------------------------------------------------------ Al iniciar

        /// <summary>Lanza la búsqueda en segundo plano y, cuando AutoCAD está libre, ofrece instalar si hay algo nuevo.</summary>
        public static void StartupCheck()
        {
            var o = AppSettings.Current.Update;
            string bundle = BundleDir();
            if (!o.AutoCheck || bundle == null) return;
            Updater.CleanOld(bundle);
            string source = Source(o);
            if (source.Length == 0) return;
            _state = 0;
            Task.Run(() =>
            {
                try
                {
                    var u = Updater.Check(source, Token, CheckTimeoutMs, out _checkError);
                    if (u != null && Updater.IsNewer(u.Version, Installed) && u.Version.ToString(3) != o.SkippedVersion) { _found = u; _state = 1; }
                    else _state = 2;
                }
                catch { _state = 2; }
            });
            AcApp.Idle += OnIdle;
        }

        static void OnIdle(object sender, EventArgs e)
        {
            if (_state == 0) return;
            AcApp.Idle -= OnIdle;
            if (_state != 1 || _found == null) return;
            try { Offer(_found, true); }
            catch (System.Exception ex) { CadUtil.Msg("IM-Terra: no se pudo mostrar el aviso de actualización: " + ex.Message); }
        }

        // ------------------------------------------------------------------ Oferta e instalación

        /// <summary>Muestra el aviso y, si se acepta, instala. <paramref name="canSkip"/>: permite «Omitir esta versión».</summary>
        public static void Offer(UpdateInfo u, bool canSkip)
        {
            CadUtil.Msg("IM-Terra " + u.Version.ToString(3) + " disponible (instalada " + Installed.ToString(3) + "). ITACTUALIZAR para instalarla.");
            using (var f = new UpdateForm(Installed, u))
            {
                var r = AcApp.ShowModalDialog(null, f, false);
                if (r == DialogResult.Yes) Install(u);
                else if (r == DialogResult.Ignore && canSkip)
                {
                    AppSettings.Current.Update.SkippedVersion = u.Version.ToString(3);
                    AppSettings.Save();
                    CadUtil.Msg("IM-Terra: no se volverá a avisar de la " + u.Version.ToString(3) + " (ITACTUALIZAR la instala igualmente).");
                }
            }
        }

        public static bool Install(UpdateInfo u)
        {
            string bundle = BundleDir();
            if (bundle == null) { CadUtil.Msg("IM-Terra: esta copia no se ha cargado desde un paquete instalado (compilación de desarrollo); use deploy\\instalar.ps1."); return false; }
            string tmp = Path.Combine(Path.GetTempPath(), "IMTerra-update");
            var old = Cursor.Current;
            try
            {
                Cursor.Current = Cursors.WaitCursor;
                CadUtil.Msg("IM-Terra: descargando " + u.Version.ToString(3) + "...");
                string zip = Updater.Fetch(u, Token, tmp, DownloadTimeoutMs);
                var res = Updater.InstallZip(zip, bundle);
                try { File.Delete(zip); } catch { }
                foreach (var m in res.Messages) CadUtil.Msg("  " + m);
                CadUtil.Msg("IM-Terra " + u.Version.ToString(3) + " instalada (" + res.Files + " ficheros). Cierre y vuelva a abrir AutoCAD para usarla.");
                if (res.Skipped > 0) CadUtil.Msg("  Aviso: " + res.Skipped + " ficheros no se pudieron sustituir; si algo falla, cierre AutoCAD y ejecute el instalador del paquete.");
                AppSettings.Current.Update.SkippedVersion = "";
                AppSettings.Save();
                AcApp.ShowAlertDialog("IM-Terra " + u.Version.ToString(3) + " instalada.\nCierre y vuelva a abrir AutoCAD para cargarla.");
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                CadUtil.Msg("IM-Terra: no hay permiso para escribir en " + bundle + ". Cierre AutoCAD y ejecute 'Instalar IM-Terra.cmd' del paquete " + u.FileName + ".");
                return false;
            }
            catch (System.Exception ex)
            {
                CadUtil.Msg("IM-Terra: no se pudo instalar la actualización: " + ex.Message);
                return false;
            }
            finally { Cursor.Current = old; }
        }
    }

    public class UpdateCommands
    {
        /// <summary>Busca ahora si hay una versión nueva y ofrece instalarla.</summary>
        [CommandMethod("ITCP", "ITACTUALIZAR", CommandFlags.Modal)]
        public void CheckNow()
        {
            try
            {
                var o = AppSettings.Current.Update;
                var k = Prompts.Keyword("IM-Terra " + UpdateService.Installed.ToString(3) + " - Actualizaciones [Buscar/Opciones]", "Buscar", "Buscar", "Opciones");
                if (k == null) return;
                if (k == "Opciones")
                {
                    if (OptionsForm.Edit("Actualizaciones de IM-Terra", ref o, "Origen de las nuevas versiones y comprobación al iniciar AutoCAD.")) { AppSettings.Current.Update = o; AppSettings.Save(); }
                    return;
                }
                string source = UpdateService.Source(o);
                if (source.Length == 0) { CadUtil.Msg("No hay origen de actualizaciones: indíquelo en ITACTUALIZAR > Opciones (carpeta de red o github:propietario/repositorio)."); return; }
                CadUtil.Msg("Buscando en " + source + " ...");
                var u = Updater.Check(source, Environment.GetEnvironmentVariable("IMTERRA_GITHUB_TOKEN"), 10000, out string error);
                if (u == null) { CadUtil.Msg("No se pudo comprobar: " + error); return; }
                if (!Updater.IsNewer(u.Version, UpdateService.Installed))
                {
                    CadUtil.Msg("IM-Terra está al día (instalada " + UpdateService.Installed.ToString(3) + ", última publicada " + u.Version.ToString(3) + ").");
                    return;
                }
                UpdateService.Offer(u, false);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }
    }
}
