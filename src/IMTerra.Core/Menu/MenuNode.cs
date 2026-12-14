using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Qué es una entrada del menú de la barra (spec 045).</summary>
    public enum MenuKind
    {
        Submenu,
        Separator,
        /// <summary>Lanza la orden de IM-Terra que cubre la función.</summary>
        Command,
        /// <summary>Lanza una orden de IM-Terra que cubre la función solo en parte.</summary>
        Partial,
        /// <summary>La hace el propio CAD: lanza su orden.</summary>
        Native,
        /// <summary>No aplica a IM-Terra (soporte o licencia de el programa de referencia, ajustes del CAD).</summary>
        NotApplicable,
        /// <summary>Todavía no está en IM-Terra.</summary>
        Pending
    }

    /// <summary>Un nodo del menú de la barra.</summary>
    public sealed class MenuNode
    {
        public MenuKind Kind;
        public string Text = "";
        /// <summary>Orden de IM-Terra o del CAD (sin guion bajo).</summary>
        public string Cmd = "";
        /// <summary>Por qué no aplica.</summary>
        public string Reason = "";
        /// <summary>Identificador de las entradas pendientes o que no aplican (<c>P001</c>…), para <c>ITNODISPONIBLE</c>.</summary>
        public string Id = "";
        /// <summary>Ruta de los submenús hasta la entrada («Superficies &gt; Geotecnia»).</summary>
        public string Path = "";
        public readonly List<MenuNode> Children = new List<MenuNode>();

        /// <summary>Texto con el que se ve en el menú.</summary>
        public string Label
        {
            get { return Kind == MenuKind.Pending ? Text + " (pendiente)" : Kind == MenuKind.NotApplicable ? Text + " (no aplica)" : Text; }
        }

        /// <summary>Todos los nodos por debajo, en orden.</summary>
        public IEnumerable<MenuNode> All()
        {
            foreach (var c in Children)
            {
                yield return c;
                foreach (var g in c.All()) yield return g;
            }
        }
    }
}
