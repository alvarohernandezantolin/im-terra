using System;
using System.Diagnostics;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.Windows;
using IMTerra.Cad;

namespace IMTerra.UI
{
    /// <summary>
    /// Versión de BricsCAD de lo que la cinta necesita de cada CAD (spec 015). Medido en BricsCAD V25 Pro: la cinta
    /// (<c>ComponentManager.Ribbon</c>) ya existe cuando el complemento se carga, tanto con <c>NETLOAD</c> como al arrancar;
    /// no hay <c>ComponentManager.ItemInitialized</c>; <c>RibbonButton</c> no tiene <c>Orientation</c>; y <b>al cambiar de espacio de
    /// trabajo BricsCAD reconstruye la cinta y se pierden las pestañas añadidas por API</b> (también las de el programa de referencia), sin que
    /// <c>WSCURRENT</c> avise a tiempo. Por eso la cinta se vigila en inactividad y se vuelve a construir si falta.
    /// Si BricsCAD no ofrece cinta (edición o versión), a los 20 s se avisa una vez de que los comandos <c>IT…</c> se escriben
    /// (<c>ITAYUDA</c> los lista). El menú de la barra no sale de la API de la cinta sino de un <c>.cui</c> parcial: lo crea
    /// <c>MenuHost</c> (spec 033), también sin cinta.
    /// </summary>
    internal static class RibbonHost
    {
        const long NoRibbonWarningMs = 20000;

        static Action _build;
        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static long _last, _start;
        static bool _warned;

        /// <summary>La cinta de BricsCAD; la variable de entorno <c>ITCP_SIN_CINTA</c> simula que no existe (solo para pruebas).</summary>
        static RibbonControl Ribbon
        {
            get { return Environment.GetEnvironmentVariable("ITCP_SIN_CINTA") != null ? null : ComponentManager.Ribbon; }
        }

        /// <summary>
        /// Ejecuta <paramref name="build"/> cuando la cinta existe y, después, cada vez que BricsCAD la reconstruya.
        /// <paramref name="build"/> debe ser idempotente (no hacer nada si la pestaña ya está).
        /// </summary>
        public static void WhenReady(Action build)
        {
            _build = build;
            _start = _clock.ElapsedMilliseconds;
            if (Ribbon != null) build();
            Application.Idle += OnIdle;
        }

        static void OnIdle(object sender, EventArgs e)
        {
            long t = _clock.ElapsedMilliseconds;
            if (t - _last < 500) return;     // la comprobación es barata, pero no hace falta en cada inactividad
            _last = t;
            if (Ribbon != null) { _build?.Invoke(); return; }
            if (!_warned && t - _start > NoRibbonWarningMs)
            {
                _warned = true;
                CadUtil.Msg("IM-Terra: esta versión de BricsCAD no ofrece la cinta: escriba los comandos IT… (ITAYUDA los lista).");
            }
        }

        /// <summary>BricsCAD no tiene orientación de botón: el tamaño (<c>Size</c>) basta.</summary>
        public static void Prepare(RibbonButton button, bool large) { }
    }
}
