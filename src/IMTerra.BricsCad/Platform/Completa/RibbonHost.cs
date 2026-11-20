using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.Windows;

namespace IMTerra.UI
{
    /// <summary>
    /// Versión de BricsCAD de lo que la cinta necesita de cada CAD (spec 015). Medido en BricsCAD V25 Pro: la cinta
    /// (<c>ComponentManager.Ribbon</c>) ya existe cuando el complemento se carga, tanto con <c>NETLOAD</c> como al arrancar;
    /// no hay <c>ComponentManager.ItemInitialized</c> (se espera en inactividad por si alguna versión la crea más tarde) y
    /// <c>RibbonButton</c> no tiene <c>Orientation</c>.
    /// </summary>
    internal static class RibbonHost
    {
        static Action _build;

        /// <summary>Ejecuta <paramref name="build"/> cuando la cinta existe (ahora o en la primera inactividad en que exista).</summary>
        public static void WhenReady(Action build)
        {
            if (ComponentManager.Ribbon != null) { build(); return; }
            _build = build;
            Application.Idle += OnIdle;
        }

        static void OnIdle(object sender, EventArgs e)
        {
            if (ComponentManager.Ribbon == null) return;
            Application.Idle -= OnIdle;
            _build?.Invoke();
        }

        /// <summary>BricsCAD no tiene orientación de botón: el tamaño (<c>Size</c>) basta.</summary>
        public static void Prepare(RibbonButton button, bool large) { }
    }
}
