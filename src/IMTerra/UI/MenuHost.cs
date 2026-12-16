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
    /// (cada 2 s): si otro complemento vuelve a cargar sus menús o cambia el espacio de trabajo y el menú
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

        /// <summary>El menú que se pone: el árbol de la spec 045 con los submenús en el orden del usuario (spec 065, RF-15).</summary>
        internal static MenuNode Planned()
            => BarMenu.Arrange(BarMenu.Tree(CommandTable.Panels), AppSettings.Current.Menu.BarOrder);

        /// <summary>
        /// Deja el menú en la barra si la configuración lo pide, o lo quita si no (idempotente). Lo llaman la inactividad y
        /// <c>ITMENU</c> al aceptar. Si cambió el orden de los submenús (T7.4), vacía el menú y lo vuelve a llenar, sin quitarlo de
        /// la barra.
        /// </summary>
        internal static void Ensure()
        {
            // Un menú que no se pudo llenar entero no se pone a medias en la barra; y no se vuelve a entrar mientras se llena
            if (_failed || _busy) return;
            bool want = AppSettings.Current.Menu.ShowMenuBar;
            object group = MainGroup();
            object menus = Get(group, "Menus");
            object popup = Find(menus, BarMenu.RootTitle);
            var tree = Planned();
            string order = string.Join("|", BarMenu.TopTitles(tree));
            if (popup != null && order != _filled)
            {
                _busy = true;
                try
                {
                    // De atrás adelante, para que no cambien los índices de lo que queda
                    for (int i = Convert.ToInt32(Get(popup, "Count")) - 1; i >= 0; i--) Call(Call(popup, "Item", i), "Delete");
                    Fill(popup, tree, _names);
                    _filled = order;
                }
                catch { _failed = true; TryRemoveFromBar(popup); throw; }
                finally { _busy = false; }
            }
            bool onBar = popup != null && (bool)Get(popup, "OnMenuBar");
            if (want == onBar) return;
            if (!want) { Call(popup, "RemoveFromMenuBar"); return; }
            if (popup == null)
            {
                _busy = true;
                try
                {
                    popup = Call(menus, "Add", BarMenu.RootTitle);
                    Fill(popup, tree, _names);
                    _filled = order;
                }
                catch { _failed = true; throw; }
                finally { _busy = false; }
            }
            object bar = Get(Get(AcApp.AcadApplication, "MenuBar"), "Count");
            Call(popup, "InsertInMenuBar", Convert.ToInt32(bar));
        }

        static void TryRemoveFromBar(object popup)
        {
            try { if ((bool)Get(popup, "OnMenuBar")) Call(popup, "RemoveFromMenuBar"); } catch { }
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
        static void Fill(object popup, MenuNode node, System.Collections.Generic.Dictionary<string, int> names)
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
                        Fill(AddSubMenu(popup, at, Clean(n.Label), names), n, names);
                        break;
                    default:
                        Call(popup, "AddMenuItem", at, Clean(n.Label), Macro(n));
                        break;
                }
            }
        }

        static bool _failed, _busy, _noMnemonic;
        /// <summary>Orden de los submenús con el que se llenó el menú; null si aún no se llenó.</summary>
        static string _filled;
        /// <summary>
        /// Nombres de submenú usados en toda la sesión: al volver a llenar el menú (otro orden) no se repite ninguno, por si AutoCAD
        /// sigue dando por usados los de los submenús borrados (H-4 del plan).
        /// </summary>
        static readonly System.Collections.Generic.Dictionary<string, int> _names = new System.Collections.Generic.Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        const char Invisible = '\u200B';

        /// <summary>
        /// Añade un submenú con un nombre que no se haya usado ya: AutoCAD no admite por COM dos submenús con el mismo nombre en el menú
        /// («La opción de menú con la etiqueta Utilidades se encuentra en el menú desplegable»). La primera vez va tal cual; las siguientes,
        /// con la tecla de acceso en otra letra (<see cref="BarMenu.SubmenuName"/>, se ve igual) y, si AutoCAD tampoco lo acepta, con
        /// espacios de anchura cero al final.
        /// </summary>
        static object AddSubMenu(object popup, int at, string label, System.Collections.Generic.Dictionary<string, int> names)
        {
            int k;
            names.TryGetValue(label, out k);
            Exception last = null;
            for (int tries = 0; tries < 20; tries++, k++)
            {
                string mnemonic = _noMnemonic ? null : BarMenu.SubmenuName(label, k);
                foreach (var name in new[] { mnemonic, k == 0 ? label : label + new string(Invisible, k) })
                {
                    if (name == null) continue;
                    try
                    {
                        object sub = Call(popup, "AddSubMenu", at, name);
                        names[label] = k + 1;
                        if (name != mnemonic && mnemonic != null && k > 0) _noMnemonic = true;
                        return sub;
                    }
                    catch (TargetInvocationException ex) { last = ex.InnerException ?? ex; }
                }
            }
            throw new InvalidOperationException("no se pudo crear el submenú «" + label + "»: " + (last != null ? last.Message : ""));
        }

        /// <summary>
        /// Para la sonda con interfaz (T6.1, RF-3, T7.4): diferencias entre el menú «IM-Terra» que hay en AutoCAD y el previsto
        /// (<see cref="Planned"/>: <see cref="BarMenu.Tree"/> en el orden del usuario),
        /// entrada a entrada (tipo, texto sin tecla de acceso y macro). Vacía si coinciden; null si el menú no está.
        /// </summary>
        internal static System.Collections.Generic.List<string> Differences()
        {
            object popup = Find(Get(MainGroup(), "Menus"), BarMenu.RootTitle);
            if (popup == null) return null;
            var diffs = new System.Collections.Generic.List<string>();
            Compare(popup, Planned(), BarMenu.RootTitle, diffs);
            return diffs;
        }

        static void Compare(object popup, MenuNode node, string path, System.Collections.Generic.List<string> diffs)
        {
            int n = Convert.ToInt32(Get(popup, "Count"));
            if (n != node.Children.Count) diffs.Add(path + ": " + n + " entradas (esperadas " + node.Children.Count + ")");
            for (int i = 0; i < Math.Min(n, node.Children.Count) && diffs.Count < 30; i++)
            {
                var want = node.Children[i];
                object item = Call(popup, "Item", i);
                int type = Convert.ToInt32(Get(item, "Type"));   // 0 entrada, 1 separador, 2 submenú
                int wantType = want.Kind == MenuKind.Separator ? 1 : want.Kind == MenuKind.Submenu ? 2 : 0;
                string where = path + " > " + (i + 1);
                if (type != wantType) { diffs.Add(where + ": tipo " + type + " (esperado " + wantType + ")"); continue; }
                if (type == 1) continue;
                string label = ((string)Get(item, "Label")).Replace("&", "").Replace(Invisible.ToString(), "");
                if (label != Clean(want.Label)) diffs.Add(where + ": «" + label + "» (esperado «" + Clean(want.Label) + "»)");
                if (type == 0 && (string)Get(item, "Macro") != Macro(want)) diffs.Add(where + " «" + label + "»: macro distinta");
                if (type == 2) Compare(Get(item, "SubMenu"), want, path + " > " + label, diffs);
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
