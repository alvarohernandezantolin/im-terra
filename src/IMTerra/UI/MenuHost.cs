using System;
using System.Diagnostics;
using System.Reflection;
using IMTerra.Cad;
using IMTerra.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace IMTerra.UI
{
    /// <summary>
    /// Menú «IM-Terra» en la barra de menús de AutoCAD (spec 065, RF-3, RF-9), con el mismo árbol que el de BricsCAD
    /// (<see cref="BarMenu.Tree"/>, spec 045). BricsCAD tiene su versión en <c>Platform\Completa\MenuHost.cs</c> (un <c>.cui</c>
    /// parcial). Aquí el menú se crea <b>en memoria por COM</b> (<c>MenuGroups</c> → <c>Menus.Add</c> → <c>InsertInMenuBar</c>), con
    /// enlace tardío para no añadir referencias, en el primer grupo de menús cargado y <b>sin guardar nunca el grupo</b>: no se
    /// toca el <c>acad.cuix</c> del usuario (H-1 del plan, se comprueba en la T4.2). Como la cinta, se vigila en inactividad
    /// (cada 2 s): si otro complemento vuelve a cargar sus menús (<c>REF7_MENU</c>) o cambia el espacio de trabajo y el menú
    /// desaparece de la barra, se vuelve a poner. Respeta «Mostrar en la barra de menús» de <c>ITMENU</c> (<see cref="MenuOptions"/>).
    /// </summary>
    internal static class MenuHost
    {
        /// <summary>En AutoCAD no se escribe ningún <c>.cui</c>: el menú se crea en memoria.</summary>
        public static string CuiPath { get { return null; } }

        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static long _last = long.MinValue / 2;
        static bool _warned;

        public static void Init()
        {
            // accoreconsole no tiene barra de menús ni COM
            if (Process.GetCurrentProcess().ProcessName.IndexOf("accoreconsole", StringComparison.OrdinalIgnoreCase) >= 0) return;
            AcApp.Idle += OnIdle;
        }

        static void OnIdle(object sender, EventArgs e)
        {
            long t = _clock.ElapsedMilliseconds;
            if (t - _last < 2000) return;
            _last = t;
            try { Ensure(); }
            catch (Exception ex) { Warn(ex.InnerException?.Message ?? ex.Message); }
            if (!_barChecked)
            {
                // RF-5 (T4.3): una sola vez por sesión, si se eligió el menú y la barra de menús está oculta; no se cambia MENUBAR
                _barChecked = true;
                try
                {
                    string w = MenuLayout.MenuBarWarning(AppSettings.Current.Menu, Convert.ToInt32(AcApp.GetSystemVariable("MENUBAR")));
                    if (w != null) CadUtil.Msg(w);
                }
                catch { }
            }
        }

        static bool _barChecked;

        /// <summary>
        /// Deja el menú en la barra si la configuración lo pide, o lo quita si no (idempotente). Lo llaman la inactividad y
        /// <c>ITMENU</c> al aceptar.
        /// </summary>
        internal static void Ensure()
        {
            bool want = AppSettings.Current.Menu.ShowMenuBar;
            object group = MainGroup();
            object menus = Get(group, "Menus");
            object popup = Find(menus, BarMenu.RootTitle);
            bool onBar = popup != null && (bool)Get(popup, "OnMenuBar");
            if (want == onBar) return;
            if (!want) { Call(popup, "RemoveFromMenuBar"); return; }
            if (popup == null)
            {
                popup = Call(menus, "Add", BarMenu.RootTitle);
                Fill(popup, BarMenu.Tree(CommandTable.Panels));
            }
            object bar = Get(Get(AcApp.AcadApplication, "MenuBar"), "Count");
            Call(popup, "InsertInMenuBar", Convert.ToInt32(bar));
        }

        /// <summary>Quita el menú de la barra (al descargar IM-Terra). No falla.</summary>
        internal static void Remove()
        {
            try
            {
                object popup = Find(Get(MainGroup(), "Menus"), BarMenu.RootTitle);
                if (popup != null && (bool)Get(popup, "OnMenuBar")) Call(popup, "RemoveFromMenuBar");
            }
            catch { }
        }

        /// <summary>Para las sondas: el menú «IM-Terra» está en la barra.</summary>
        internal static bool OnMenuBar()
        {
            object popup = Find(Get(MainGroup(), "Menus"), BarMenu.RootTitle);
            return popup != null && (bool)Get(popup, "OnMenuBar");
        }

        /// <summary>El primer grupo de menús cargado (el principal, <c>ACAD</c>): ahí se añade el menú, sin guardarlo.</summary>
        static object MainGroup()
        {
            object groups = Get(AcApp.AcadApplication, "MenuGroups");
            if (Convert.ToInt32(Get(groups, "Count")) == 0) throw new InvalidOperationException("AutoCAD no tiene ningún grupo de menús cargado");
            return Call(groups, "Item", 0);
        }

        static object Find(object menus, string name)
        {
            int n = Convert.ToInt32(Get(menus, "Count"));
            for (int i = 0; i < n; i++)
            {
                object m = Call(menus, "Item", i);
                if (string.Equals((string)Get(m, "NameNoMnemonic"), name, StringComparison.OrdinalIgnoreCase)) return m;
            }
            return null;
        }

        /// <summary>Copia el árbol en el menú: submenús, separadores y entradas con su orden (las mismas macros que el <c>.cui</c> de BricsCAD).</summary>
        static void Fill(object popup, MenuNode node)
        {
            foreach (var n in node.Children)
            {
                int at = Convert.ToInt32(Get(popup, "Count"));
                switch (n.Kind)
                {
                    case MenuKind.Separator:
                        Call(popup, "AddSeparator", at);
                        break;
                    case MenuKind.Submenu:
                        Fill(Call(popup, "AddSubMenu", at, Clean(n.Label)), n);
                        break;
                    default:
                        Call(popup, "AddMenuItem", at, Clean(n.Label), Macro(n));
                        break;
                }
            }
        }

        /// <summary>Macro de una entrada; en los menús por COM, <c>^C</c> se escribe con el carácter 3.</summary>
        static string Macro(MenuNode n)
        {
            const string cancel = "\x03\x03";
            switch (n.Kind)
            {
                case MenuKind.Native: return cancel + "_." + n.Cmd + " ";
                case MenuKind.Pending:
                case MenuKind.NotApplicable: return cancel + "_" + BarMenu.UnavailableCommand + " " + n.Id + " ";
                default: return cancel + "_" + n.Cmd + " ";
            }
        }

        /// <summary>Como en el <c>.cui</c> de BricsCAD: «&amp;» marcaría una tecla de acceso.</summary>
        static string Clean(string name) { return name.Replace("&", "y"); }

        static object Get(object o, string prop)
        {
            return o.GetType().InvokeMember(prop, BindingFlags.GetProperty, null, o, null);
        }

        static object Call(object o, string method, params object[] args)
        {
            return o.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, o, args);
        }

        static void Warn(string reason)
        {
            if (_warned) return;
            _warned = true;
            CadUtil.Msg("IM-Terra: no se pudo añadir el menú a la barra (" + reason + "). La cinta y los comandos IT… funcionan igual (ITAYUDA los lista).");
        }
    }
}
