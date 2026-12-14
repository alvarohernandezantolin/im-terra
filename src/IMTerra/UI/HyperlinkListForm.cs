using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace IMTerra.UI
{
    /// <summary>
    /// Lista de los hipervínculos de un punto con <i>Abrir</i> (spec 054, RF-8; el cuadro <c>hipervinculos</c> de el programa de referencia). Solo se muestra si el
    /// punto tiene más de uno.
    /// </summary>
    public class HyperlinkListForm : Form
    {
        readonly ListBox _list;

        public HyperlinkListForm(IList<string> links)
        {
            Text = "Hipervínculos";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(460, 240);
            var lbl = new Label { Text = "El punto tiene " + links.Count + " hipervínculos. Elija el que quiere abrir:", AutoSize = true, Location = new Point(12, 10) };
            _list = new ListBox { Location = new Point(12, 32), Size = new Size(436, 160), IntegralHeight = false, HorizontalScrollbar = true };
            foreach (var l in links) _list.Items.Add(new Item(l));
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            var open = new Button { Text = "Abrir", DialogResult = DialogResult.OK, Location = new Point(292, 204), Size = new Size(75, 26) };
            var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Location = new Point(373, 204), Size = new Size(75, 26) };
            _list.DoubleClick += (s, e) => { if (_list.SelectedIndex >= 0) { DialogResult = DialogResult.OK; Close(); } };
            Controls.AddRange(new Control[] { lbl, _list, open, cancel });
            AcceptButton = open; CancelButton = cancel;
        }

        /// <summary>Un enlace en la lista: primero el nombre del fichero (lo que se reconoce) y después su carpeta.</summary>
        sealed class Item
        {
            public readonly string Link;
            public Item(string link) { Link = link; }
            public override string ToString()
            {
                try
                {
                    string name = Path.GetFileName(Link), dir = Path.GetDirectoryName(Link);
                    return string.IsNullOrEmpty(name) || string.IsNullOrEmpty(dir) ? Link : name + "   —   " + dir;
                }
                catch { return Link; }
            }
        }

        public string Selected { get { return (_list.SelectedItem as Item)?.Link; } }

        /// <summary>El enlace elegido o <c>null</c> si se cancela.</summary>
        public static string Choose(IList<string> links)
        {
            using (var f = new HyperlinkListForm(links))
                return f.ShowDialog() == DialogResult.OK ? f.Selected : null;
        }

        /// <summary>Captura del cuadro para la sonda (fuera de la pantalla).</summary>
        internal static Bitmap Snapshot(IList<string> links)
        {
            using (var f = new HyperlinkListForm(links) { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000) })
            {
                f.Show();
                Application.DoEvents();
                var bmp = new Bitmap(f.Width, f.Height);
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                f.Hide();
                return bmp;
            }
        }
    }
}
