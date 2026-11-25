using System;
using System.IO;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using IMTerra.Cad;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Menú «IM-Terra» en la barra de menús de BricsCAD (spec 033). La API .NET no crea menús, pero sí carga un <c>.cui</c> parcial
    /// (<c>Application.LoadPartialMenu</c>), como hace el programa de referencia con el suyo. Medido en BricsCAD V25 Pro (T0 de la 033):
    /// la carga no abre diálogos, es idempotente, el menú aparece al instante en todos los espacios de trabajo y no hace falta
    /// <c>menucmd</c>; <b>BricsCAD anota el parcial en el <c>.cui</c> activo y el menú sale solo al reiniciar</b>, aunque IM-Terra
    /// no se cargue, hasta que se descarga (<c>UnloadPartialMenu</c>, o el desinstalador). Por eso aquí solo se asegura que el
    /// grupo está cargado con el contenido actual: el <c>.cui</c> se regenera desde <see cref="CommandTable"/> (la tabla de la
    /// cinta) en una carpeta propia y, si el grupo ya estaba cargado con otro contenido, se descarga y se vuelve a cargar.
    /// Si algo falla se avisa una vez y IM-Terra sigue funcionando (cinta y comandos <c>IT…</c>).
    /// </summary>
    internal static class MenuHost
    {
        static bool _warned;

        /// <summary>Carpeta y fichero del <c>.cui</c> generado (propios de IM-Terra, nunca en la carpeta de BricsCAD).</summary>
        public static string CuiPath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IMTerra", "menu", "imterra.cui");
            }
        }

        /// <summary>Se ejecuta en la primera inactividad (no durante la carga, cuando BricsCAD aún puede estar arrancando).</summary>
        public static void Init()
        {
            Application.Idle += OnIdle;
        }

        static void OnIdle(object sender, EventArgs e)
        {
            Application.Idle -= OnIdle;
            try { Ensure(); }
            catch (System.Exception ex) { Warn(ex.Message); }
        }

        /// <summary>Deja el grupo <c>IMTERRA</c> cargado con el contenido de la tabla actual (idempotente).</summary>
        internal static void Ensure()
        {
            // Solo para pruebas: simula que BricsCAD no puede cargar el menú
            if (Environment.GetEnvironmentVariable("ITCP_SIN_MENU") != null) throw new InvalidOperationException("fallo simulado (ITCP_SIN_MENU)");

            string path = CuiPath;
            string text = MenuCui.Build(CommandTable.Panels);
            bool same = File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == text;
            bool loaded = Application.IsMenuGroupLoaded(MenuCui.Group);
            if (loaded && same) return;

            if (!same)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (loaded) Unload(path);     // el contenido cambió: se descarga el antiguo antes de escribir el nuevo
                File.WriteAllText(path, text, new UTF8Encoding(false));
            }
            // Medido en la 033 (T4.1): si alguien borra el .cui mientras BricsCAD lo tiene anotado en su interfaz, al cargarlo otra vez
            // BricsCAD añade una segunda línea PartialMenuFile igual (el menú sale una sola vez; UnloadPartialMenu antes de cargar no la
            // evita). Es inocuo y el desinstalador deja la interfaz limpia (ver deploy\bricscad).
            Application.LoadPartialMenu(path);
            if (!Application.IsMenuGroupLoaded(MenuCui.Group)) throw new InvalidOperationException("BricsCAD no cargó el grupo de menú " + MenuCui.Group);
        }

        static void Unload(string path)
        {
            Application.UnloadPartialMenu(path);
            if (Application.IsMenuGroupLoaded(MenuCui.Group))
                throw new InvalidOperationException("el grupo de menú " + MenuCui.Group + " está cargado desde otro fichero y no se pudo descargar");
        }

        static void Warn(string reason)
        {
            if (_warned) return;
            _warned = true;
            CadUtil.Msg("IM-Terra: no se pudo añadir el menú a la barra (" + reason + "). La cinta y los comandos IT… funcionan igual (ITAYUDA los lista).");
        }
    }
}
