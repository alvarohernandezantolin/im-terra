using System;
using Autodesk.AutoCAD.ApplicationServices;

namespace IMTerra.Cad
{
    /// <summary>
    /// Vuelve a mostrar el mensaje en curso (con sus opciones) cuando cambia la vista durante un comando
    /// (zoom con la rueda, encuadre, ventana bloqueada de una presentación que pasa a espacio papel y vuelve...),
    /// para que la línea de comandos no se quede sólo con el nombre del comando.
    /// </summary>
    public sealed class PromptKeeper : IDisposable
    {
        readonly Document _doc;
        // Espera a que la vista se quede quieta para escribir el mensaje una sola vez
        readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 450 };

        /// <summary>Mensaje que se está pidiendo ahora (sin el salto de línea inicial).</summary>
        public string Text;

        public PromptKeeper(Document doc)
        {
            _doc = doc;
            _doc.CommandEnded += OnEnded;
            _doc.CommandCancelled += OnEnded;
            _doc.ViewChanged += OnViewChanged;
            _timer.Tick += (s, e) => { _timer.Stop(); Reprint(); };
        }

        static bool IsView(string cmd)
        {
            cmd = (cmd ?? "").TrimStart('\'', '_', '.', '-').ToUpperInvariant();
            return cmd == "ZOOM" || cmd == "PAN" || cmd == "3DORBIT" || cmd == "REDRAW" || cmd == "REGEN" || cmd == "VIEW" || cmd == "NAVSWHEEL" || cmd == "MSPACE" || cmd == "PSPACE";
        }

        void OnEnded(object sender, CommandEventArgs e)
        {
            if (IsView(e.GlobalCommandName)) Restart();
        }

        void OnViewChanged(object sender, EventArgs e) => Restart();

        void Restart()
        {
            if (string.IsNullOrEmpty(Text)) return;
            _timer.Stop();
            _timer.Start();
        }

        void Reprint()
        {
            if (string.IsNullOrEmpty(Text)) return;
            try { _doc.Editor.WriteMessage("\n" + Text); } catch { }
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Dispose();
            _doc.CommandEnded -= OnEnded;
            _doc.CommandCancelled -= OnEnded;
            _doc.ViewChanged -= OnViewChanged;
        }
    }
}
