using System;
using System.Drawing;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Aviso de nueva versión: Sí = instalar, No = más tarde, Ignore = omitir esta versión.</summary>
    public sealed class UpdateForm : Form
    {
        public UpdateForm(Version installed, UpdateInfo available)
        {
            Text = "IM-Terra: nueva versión";
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(500, 330);

            var title = new Label
            {
                Text = "Hay una versión nueva de IM-Terra",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                Location = new Point(16, 14), AutoSize = true
            };
            var sub = new Label
            {
                Text = "Disponible: " + available.Version.ToString(3) + (string.IsNullOrEmpty(available.Date) ? "" : " (" + available.Date + ")")
                       + "     Instalada: " + installed.ToString(3),
                Location = new Point(18, 46), AutoSize = true
            };
            var notes = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = SystemColors.Window,
                Location = new Point(18, 76), Size = new Size(464, 190),
                Text = string.IsNullOrWhiteSpace(available.Notes) ? "(Sin notas de la versión.)" : available.Notes.Replace("\r\n", "\n").Replace("\n", Environment.NewLine)
            };
            var hint = new Label
            {
                Text = "Se instala en un momento; los cambios se cargan la próxima vez que abra AutoCAD.",
                Location = new Point(18, 274), Size = new Size(464, 18)
            };
            var ok = new Button { Text = "Instalar ahora", DialogResult = DialogResult.Yes, Location = new Point(18, 296), Size = new Size(120, 28) };
            var later = new Button { Text = "Más tarde", DialogResult = DialogResult.No, Location = new Point(146, 296), Size = new Size(100, 28) };
            var skip = new Button { Text = "Omitir esta versión", DialogResult = DialogResult.Ignore, Location = new Point(342, 296), Size = new Size(140, 28) };
            Controls.AddRange(new Control[] { title, sub, notes, hint, ok, later, skip });
            AcceptButton = ok;
            CancelButton = later;
            Shown += (s, e) => { notes.SelectionStart = 0; notes.SelectionLength = 0; ok.Focus(); };
        }
    }
}
