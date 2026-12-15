using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// «Conversión de Ficheros de Ejes» (spec 062c, RF-5; §80.2): la lista de formatos de entrada con <i>Convertir a REF…</i> y la de formatos de salida
    /// con <i>Convertir desde REF…</i>. Cada botón se activa al elegir un formato de su lista.
    /// </summary>
    public class AxisConvertForm : Form
    {
        readonly ListBox _in = new ListBox(), _out = new ListBox();
        readonly Button _toRefFormat, _fromRefFormat;

        /// <summary>true si se pidió convertir a .EJE; false, desde .EJE.</summary>
        public bool ToRefFormat { get; private set; }
        /// <summary>El formato elegido en la lista del botón pulsado.</summary>
        public AxisFormat Format { get; private set; }
        public int InputIndex { get { return _in.SelectedIndex; } }
        public int OutputIndex { get { return _out.SelectedIndex; } }

        public AxisConvertForm(int input, int output)
        {
            TraceUi.Setup(this, "Conversión de Ficheros de Ejes", 520, 270);
            var gIn = new GroupBox { Text = "Formato de entrada", Left = 10, Top = 8, Width = 245, Height = 216 };
            var gOut = new GroupBox { Text = "Formato de salida", Left = 265, Top = 8, Width = 245, Height = 216 };
            Controls.Add(gIn); Controls.Add(gOut);
            foreach (var lb in new[] { _in, _out })
            {
                lb.SetBounds(10, 22, 225, 140); lb.IntegralHeight = false;
                foreach (var f in AxisFormats.All) lb.Items.Add(AxisFormats.Name(f));
            }
            gIn.Controls.Add(_in); gOut.Controls.Add(_out);
            _toRefFormat = new Button { Text = "Convertir a REF...", Left = 10, Top = 172, Width = 225, Height = 30 };
            _fromRefFormat = new Button { Text = "Convertir desde REF...", Left = 10, Top = 172, Width = 225, Height = 30 };
            gIn.Controls.Add(_toRefFormat); gOut.Controls.Add(_fromRefFormat);
            _toRefFormat.Click += (s, e) => Done(true, _in.SelectedIndex);
            _fromRefFormat.Click += (s, e) => Done(false, _out.SelectedIndex);
            _in.SelectedIndexChanged += (s, e) => _toRefFormat.Enabled = _in.SelectedIndex >= 0;
            _out.SelectedIndexChanged += (s, e) => _fromRefFormat.Enabled = _out.SelectedIndex >= 0;
            _in.DoubleClick += (s, e) => { if (_in.SelectedIndex >= 0) Done(true, _in.SelectedIndex); };
            _out.DoubleClick += (s, e) => { if (_out.SelectedIndex >= 0) Done(false, _out.SelectedIndex); };
            if (input >= 0 && input < _in.Items.Count) _in.SelectedIndex = input;
            if (output >= 0 && output < _out.Items.Count) _out.SelectedIndex = output;
            _toRefFormat.Enabled = _in.SelectedIndex >= 0; _fromRefFormat.Enabled = _out.SelectedIndex >= 0;
            var cancel = TraceUi.Btn(this, "Anular", 420, 232, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            CancelButton = cancel;
        }

        void Done(bool toRefFormat, int index)
        {
            if (index < 0) return;
            ToRefFormat = toRefFormat; Format = AxisFormats.All[index];
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }

        /// <summary>
        /// Elige una de las alineaciones de un LandXML (cuadro <c>selxmleje</c> de el programa de referencia); con una sola no pregunta. Devuelve el índice o -1 si se anula.
        /// </summary>
        public static int ChooseAlignment(IWin32Window owner, IList<string> names)
        {
            if (names.Count == 1) return 0;
            using (var f = new Form())
            {
                TraceUi.Setup(f, "Seleccione el eje del fichero LandXML", 320, 260);
                var lb = new ListBox { Left = 10, Top = 10, Width = 300, Height = 200, IntegralHeight = false };
                foreach (var n in names) lb.Items.Add(string.IsNullOrEmpty(n) ? "(sin nombre)" : n);
                lb.SelectedIndex = 0;
                f.Controls.Add(lb);
                var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Left = 128, Top = 222, Width = 86, Height = 28 };
                var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Left = 222, Top = 222, Width = 86, Height = 28 };
                f.Controls.Add(ok); f.Controls.Add(cancel); f.AcceptButton = ok; f.CancelButton = cancel;
                lb.DoubleClick += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                return f.ShowDialog(owner) == DialogResult.OK ? lb.SelectedIndex : -1;
            }
        }
    }
}
