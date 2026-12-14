using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace IMTerra.UI
{
    /// <summary>
    /// «Selección de Capas de Prospecciones» (spec 048): qué capas de geotecnia entran y en qué orden. Todas vienen marcadas, como en
    /// el programa de referencia; con «Subir» y «Bajar» se ordenan las columnas del listado.
    /// </summary>
    public class LayerPickForm : Form
    {
        readonly CheckedListBox _list = new CheckedListBox { CheckOnClick = true, IntegralHeight = false };

        public LayerPickForm(string title, IEnumerable<string> layers)
        {
            Text = title;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(320, 300);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowIcon = false;
            ShowInTaskbar = false;

            var label = new Label { Text = "Capas de geotecnia (marcadas, y en este orden):", Location = new Point(12, 10), AutoSize = true };
            _list.SetBounds(12, 32, 200, 214);
            foreach (string l in layers) _list.Items.Add(l, true);
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            Controls.Add(label);
            Controls.Add(_list);

            int y = 32;
            foreach (var b in new[]
            {
                Tuple.Create("Subir", (Action)(() => Move(-1))), Tuple.Create("Bajar", (Action)(() => Move(1))),
                Tuple.Create("Todas", (Action)(() => CheckAll(true))), Tuple.Create("Ninguna", (Action)(() => CheckAll(false)))
            })
            {
                var button = new Button { Text = b.Item1, Location = new Point(222, y), Size = new Size(86, 28) };
                var action = b.Item2;
                button.Click += (s, e) => action();
                Controls.Add(button);
                y += 34;
            }
            var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Location = new Point(124, 260), Size = new Size(86, 28) };
            var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Location = new Point(222, 260), Size = new Size(86, 28) };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        /// <summary>Las capas marcadas, en el orden de la lista.</summary>
        public List<string> Selected { get { return _list.CheckedItems.Cast<string>().ToList(); } }

        new void Move(int step)
        {
            int i = _list.SelectedIndex, j = i + step;
            if (i < 0 || j < 0 || j >= _list.Items.Count) return;
            object item = _list.Items[i];
            bool on = _list.GetItemChecked(i);
            _list.Items.RemoveAt(i);
            _list.Items.Insert(j, item);
            _list.SetItemChecked(j, on);
            _list.SelectedIndex = j;
        }

        void CheckAll(bool on)
        {
            for (int i = 0; i < _list.Items.Count; i++) _list.SetItemChecked(i, on);
        }
    }
}
