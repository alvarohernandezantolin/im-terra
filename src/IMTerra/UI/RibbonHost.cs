using System;
using System.Diagnostics;
using Autodesk.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace IMTerra.UI
{
    /// <summary>
    /// Lo que la cinta necesita de cada CAD y que no es igual en todos (spec 015): cuándo existe la cinta y cómo se prepara un botón.
    /// Esta es la versión de AutoCAD (<c>Autodesk.Windows</c>); BricsCAD tiene la suya en <c>Platform\Completa\RibbonHost.cs</c>.
    /// <para>
    /// Spec 065, RF-9: AutoCAD rehace la cinta, y se pierden las pestañas añadidas por API, no solo al cambiar de espacio de
    /// trabajo: también cuando otro complemento vuelve a cargar sus menús (observado el 14/12/2026 con <c>REF7_MENU</c> de
    /// el programa de referencia). Por eso, como en BricsCAD, la cinta se vigila en inactividad y <c>build</c> (idempotente) vuelve a poner las
    /// pestañas si faltan.
    /// </para>
    /// </summary>
    internal static class RibbonHost
    {
        static Action _build;
        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static long _last;

        /// <summary>
        /// Ejecuta <paramref name="build"/> cuando la cinta existe (ahora, o cuando AutoCAD termine de crearla) y, después, cada
        /// vez que AutoCAD la reconstruya. <paramref name="build"/> debe ser idempotente (no hacer nada si las pestañas ya están).
        /// </summary>
        public static void WhenReady(Action build)
        {
            _build = build;
            if (ComponentManager.Ribbon != null) build();
            else ComponentManager.ItemInitialized += OnItemInitialized;
            AcApp.Idle += OnIdle;
        }

        static void OnItemInitialized(object sender, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon == null) return;
            ComponentManager.ItemInitialized -= OnItemInitialized;
            _build?.Invoke();
        }

        static void OnIdle(object sender, EventArgs e)
        {
            long t = _clock.ElapsedMilliseconds;
            if (t - _last < 500) return;     // la comprobación es barata, pero no hace falta en cada inactividad
            _last = t;
            if (ComponentManager.Ribbon == null) return;
            try { _build?.Invoke(); }
            catch { /* la cinta a medio reconstruir: se reintenta en la siguiente inactividad */ }
        }

        /// <summary>Ajusta un botón recién creado: los grandes llevan el icono encima del texto y los pequeños a su lado.</summary>
        public static void Prepare(RibbonButton button, bool large)
        {
            button.Orientation = large ? System.Windows.Controls.Orientation.Vertical : System.Windows.Controls.Orientation.Horizontal;
        }
    }
}
