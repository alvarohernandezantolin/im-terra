using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Cuadro «Estudio de Visibilidad» (spec 062d, RF-6; <c>oplisvisV8</c> de el programa de referencia, §80.1): eje y velocidad (informativos), tramo, sentido, modo de la
    /// distancia de parada y alturas y desplazamiento del conductor, con una vista previa de la sección: la calzada, el conductor a la derecha del eje, el
    /// ojo y el obstáculo a sus alturas sobre la rasante. Sin <i>Barreras visuales</i> (D-3).
    /// </summary>
    public class VisibilityForm : Form
    {
        readonly TextBox _pk0 = new TextBox(), _pk1 = new TextBox(), _int = new TextBox(), _eye = new TextBox(), _tgt = new TextBox(), _off = new TextBox();
        readonly RadioButton _dir = new RadioButton { Text = "Directo" }, _inv = new RadioButton { Text = "Inverso" };
        readonly RadioButton _proj = new RadioButton { Text = "Velocidad de proyecto" }, _oper = new RadioButton { Text = "Velocidad de operación" };
        readonly Panel _preview = new Panel { BackColor = Previews.Background };
        readonly Label _err = new Label { ForeColor = Color.Firebrick };
        readonly double _speed, _axisStart, _axisEnd;

        public VisibilityRequest Request { get; private set; }

        public VisibilityForm(string axisName, double speed, double axisStart, double axisEnd, AxisUtilSettings cfg)
        {
            _speed = speed; _axisStart = axisStart; _axisEnd = axisEnd;
            TraceUi.Setup(this, "Estudio de Visibilidad", 640, 360);
            Controls.Add(new Label { Text = "Eje", Left = 10, Top = 8, Width = 60 });
            Controls.Add(new Label { Text = "Nombre", Left = 10, Top = 26, Width = 60 });
            Controls.Add(new Label { Text = axisName, Left = 74, Top = 26, Width = 160 });
            Controls.Add(new Label { Text = "Velocidad (Km/h)", Left = 250, Top = 26, Width = 110 });
            Controls.Add(new Label { Text = speed.ToString("0.000", TraceUi.Inv), Left = 362, Top = 26, Width = 70 });

            var tramo = new GroupBox { Text = "Tramo", Left = 10, Top = 50, Width = 260, Height = 100 };
            Field(tramo, "PK Inicial", _pk0, 20, axisStart.ToString("0.000", TraceUi.Inv));
            Field(tramo, "PK Final", _pk1, 46, axisEnd.ToString("0.000", TraceUi.Inv));
            Field(tramo, "Intervalo", _int, 72, cfg.VisibInterval.ToString("0.000", TraceUi.Inv));
            Controls.Add(tramo);
            var sentido = new GroupBox { Text = "Sentido", Left = 280, Top = 50, Width = 150, Height = 100 };
            _dir.SetBounds(12, 26, 120, 22); _inv.SetBounds(12, 56, 120, 22);
            sentido.Controls.Add(_dir); sentido.Controls.Add(_inv);
            (cfg.VisibReverse ? _inv : _dir).Checked = true;
            Controls.Add(sentido);

            var parada = new GroupBox { Text = "Cálculo de distancia de parada", Left = 10, Top = 156, Width = 260, Height = 84 };
            _proj.SetBounds(12, 24, 230, 22); _oper.SetBounds(12, 50, 230, 22);
            parada.Controls.Add(_proj); parada.Controls.Add(_oper);
            (cfg.VisibOperating ? _oper : _proj).Checked = true;
            Controls.Add(parada);
            var vis = new GroupBox { Text = "Cálculo de visibilidad de parada", Left = 280, Top = 156, Width = 350, Height = 100 };
            Field(vis, "Altura de vista conductor", _eye, 22, cfg.VisibEyeHeight.ToString("0.000", TraceUi.Inv), 200);
            Field(vis, "Altura del obstáculo", _tgt, 48, cfg.VisibTargetHeight.ToString("0.000", TraceUi.Inv), 200);
            Field(vis, "Desplazamiento del conductor", _off, 74, cfg.VisibOffset.ToString("0.000", TraceUi.Inv), 200);
            Controls.Add(vis);

            _preview.SetBounds(440, 8, 190, 142);
            _preview.Paint += (s, e) => PaintPreview(e.Graphics, _preview.ClientRectangle);
            Controls.Add(_preview);
            foreach (var tb in new[] { _eye, _tgt, _off }) tb.TextChanged += (s, e) => _preview.Invalidate();

            _err.SetBounds(10, 268, 620, 34); Controls.Add(_err);
            var ok = TraceUi.Btn(this, "Aceptar", 440, 320, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 540, 320, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        static void Field(Control parent, string label, TextBox box, int top, string value, int labelWidth = 90)
        {
            parent.Controls.Add(new Label { Text = label, Left = 10, Top = top + 3, Width = labelWidth });
            box.SetBounds(12 + labelWidth, top, 120, 23); box.Text = value;
            parent.Controls.Add(box);
        }

        double Value(TextBox tb, double def) { double v; return TraceUi.TryParse(tb.Text, out v) ? v : def; }

        /// <summary>La sección con el conductor (a la derecha del eje), su ojo y el obstáculo a sus alturas sobre la rasante.</summary>
        void PaintPreview(Graphics g, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            double eye = Math.Max(0, Value(_eye, 1.1)), tgt = Math.Max(0, Value(_tgt, 0.5)), off = Math.Max(Value(_off, 1.5), VisibilityStudy.MinOffset);
            double half = Math.Max(4, off + 2), top = Math.Max(eye, tgt) + 0.6;
            float sx = (float)((r.Width - 20) / (2 * half)), sy = (float)((r.Height - 40) / top), s = Math.Min(sx, sy);
            float cx = r.Width / 2f, by = r.Height - 22;
            Func<double, double, PointF> P = (x, z) => new PointF(cx + (float)(x * s), by - (float)(z * s));
            using (var road = new Pen(Color.Silver, 2)) g.DrawLine(road, P(-half, 0), P(half, 0));
            using (var axis = new Pen(Color.Gold, 1) { DashStyle = DashStyle.Dash }) g.DrawLine(axis, P(0, -0.3), P(0, top));
            using (var pen = new Pen(Color.LightSkyBlue, 2)) g.DrawLine(pen, P(off, 0), P(off, eye));
            using (var pen = new Pen(Color.OrangeRed, 3)) g.DrawLine(pen, P(off + 0.35, 0), P(off + 0.35, tgt));
            using (var b = new SolidBrush(Color.LightSkyBlue)) { var e = P(off, eye); g.FillEllipse(b, e.X - 4, e.Y - 4, 8, 8); }
            using (var f = new Font("Segoe UI", 7.5f))
            using (var b = new SolidBrush(Color.Gainsboro))
            {
                var axisLabel = P(0, 0); g.DrawString("eje", f, b, axisLabel.X - 9, axisLabel.Y + 3);
                var eyePt = P(off, eye); g.DrawString("ojo " + eye.ToString("0.00", TraceUi.Inv), f, b, eyePt.X - 18, eyePt.Y - 18);
                var tgtPt = P(off + 0.35, 0); g.DrawString("obstáculo " + tgt.ToString("0.00", TraceUi.Inv), f, b, tgtPt.X - 28, tgtPt.Y + 3);
                g.DrawString("conductor a " + off.ToString("0.00", TraceUi.Inv) + " a la derecha del eje", f, b, 4, 4);
            }
        }

        void Accept()
        {
            double pk0, pk1, iv, eye, tgt, off;
            if (!TraceUi.TryParse(_pk0.Text, out pk0) || !TraceUi.TryParse(_pk1.Text, out pk1)) { _err.Text = "P.K. no válido."; return; }
            if (pk0 > pk1) { _err.Text = "El P.K. inicial es mayor que el final."; return; }
            if (!TraceUi.TryParse(_int.Text, out iv) || !(iv > 0)) { _err.Text = "El intervalo debe ser positivo."; return; }
            if (!TraceUi.TryParse(_eye.Text, out eye) || eye < 0 || !TraceUi.TryParse(_tgt.Text, out tgt) || tgt < 0) { _err.Text = "Las alturas deben ser números no negativos."; return; }
            if (!TraceUi.TryParse(_off.Text, out off) || off < 0) { _err.Text = "El desplazamiento debe ser un número no negativo."; return; }
            if (pk1 < _axisStart || pk0 > _axisEnd) { _err.Text = "El tramo está fuera del eje (" + _axisStart.ToString("0.000", TraceUi.Inv) + " a " + _axisEnd.ToString("0.000", TraceUi.Inv) + ")."; return; }
            Request = new VisibilityRequest
            {
                PkStart = pk0, PkEnd = pk1, Interval = iv, Reverse = _inv.Checked, Speed = _speed, OperatingSpeed = _oper.Checked,
                EyeHeight = eye, TargetHeight = tgt, Offset = off
            };
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }
}
