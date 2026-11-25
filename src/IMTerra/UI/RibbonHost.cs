using System;
using Autodesk.Windows;

namespace IMTerra.UI
{
    /// <summary>
    /// Lo que la cinta necesita de cada CAD y que no es igual en todos (spec 015): cuándo existe la cinta y cómo se prepara un botón.
    /// Esta es la versión de AutoCAD (<c>Autodesk.Windows</c>); BricsCAD tiene la suya en <c>Platform\Completa\RibbonHost.cs</c>.
    /// </summary>
    internal static class RibbonHost
    {
        /// <summary>Ejecuta <paramref name="build"/> cuando la cinta existe (ahora, o cuando AutoCAD termine de crearla).</summary>
        public static void WhenReady(Action build)
        {
            if (ComponentManager.Ribbon != null) { build(); return; }
            ComponentManager.ItemInitialized += OnItemInitialized;
            _build = build;
        }

        static Action _build;

        static void OnItemInitialized(object sender, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon == null) return;
            ComponentManager.ItemInitialized -= OnItemInitialized;
            _build?.Invoke();
        }

        /// <summary>Ajusta un botón recién creado: los grandes llevan el icono encima del texto y los pequeños a su lado.</summary>
        public static void Prepare(RibbonButton button, bool large)
        {
            button.Orientation = large ? System.Windows.Controls.Orientation.Vertical : System.Windows.Controls.Orientation.Horizontal;
        }
    }
}
