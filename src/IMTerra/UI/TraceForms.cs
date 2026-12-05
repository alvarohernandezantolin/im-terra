using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Los 14 procedimientos de dibujo de Alineaciones (spec 056) con su orden y un ejemplo resuelto con el núcleo (iconos de la paleta).</summary>
    public static class TraceProcedures
    {
        public static readonly string[][] All =
        {
            new[] { "Recta Aislada...", "ITALINRECTA" },
            new[] { "Recta entre curvas", "ITALINRECTACURVAS" },
            new[] { "Curva Aislada...", "ITALINCURVA" },
            new[] { "Curva por origen y centro", "ITALINCURVACENTRO" },
            new[] { "Curva por tres puntos", "ITALINCURVATRESP" },
            new[] { "Curva tangente a dos rectas o curvas", "ITALINCURVATAN" },
            new[] { "Clotoide Aislada...", "ITALINCLOT" },
            new[] { "Clotoide-Curva-Clotoide entre rectas", "ITALINCLCURCL" },
            new[] { "Clotoide-Clotoide entre rectas", "ITALINCLCL" },
            new[] { "Clotoide-Recta-Clotoide entre curvas", "ITALINCLRECCL" },
            new[] { "Clotoide-Clotoide entre curvas", "ITALINCLCLCURVAS" },
            new[] { "Clotoide entre dos curvas", "ITALINCLCURVAS" },
            new[] { "Tangente a Recta y Curva", "ITALINCLTANCURVA" },
            new[] { "Tangente a Recta y Punto Final", "ITALINCLTANPUNTO" },
        };

        /// <summary>Elemento de dibujo de una referencia (recta tal cual; curva antihoraria de A0 a A1).</summary>
        public static TraceElement RefElement(TraceRef r)
        {
            if (r.IsLine) return TraceElement.NewLine(r.X1, r.Y1, AxisMath.AzimuthGon(r.X2 - r.X1, r.Y2 - r.Y1), r.Length);
            double span = (r.A1 - r.A0) % (2 * Math.PI); if (span <= 0) span += 2 * Math.PI;
            return TraceBuild.FromCenter(r.Cx + r.R * Math.Cos(r.A0), r.Cy + r.R * Math.Sin(r.A0), r.Cx, r.Cy, r.R, false, span);
        }

        /// <summary>Ejemplo del procedimiento <paramref name="i"/>: elementos nuevos y referencias; null si falla.</summary>
        public static Tuple<List<TraceElement>, List<TraceElement>> Demo(int i)
        {
            try
            {
                var l1 = TraceRef.Line(0, 0, 100, 0, 50, 0);
                var l2 = TraceRef.Line(100, 0, 170.71, 70.71, 135, 35);
                var c1 = TraceRef.Arc(0, 0, 30, 0, Math.PI, 0, 30);
                var c2 = TraceRef.Arc(110, 0, 40, 0, Math.PI, 110, 40);
                TraceSolution s = null;
                List<TraceElement> refs = new List<TraceElement>();
                switch (i)
                {
                    case 0: return Tuple.Create(new List<TraceElement> { TraceElement.NewLine(0, 0, 50, 100) }, refs);
                    case 1: s = TraceCurves.LineBetween(TraceRef.Arc(0, 0, 30, 0, Math.PI, 0, 30), TraceRef.Arc(200, 0, 30, 0, Math.PI, 200, 30)); break;
                    case 2: return Tuple.Create(new List<TraceElement> { TraceElement.NewArc(0, 0, 0, 50, 60) }, refs);
                    case 3: return Tuple.Create(new List<TraceElement> { TraceBuild.ArcOriginCenter(0, 0, 50, 0, 50, 100) }, new List<TraceElement> { TraceElement.NewLine(0, 0, 100, 50) });
                    case 4: return Tuple.Create(new List<TraceElement> { TraceBuild.ArcThreePoints(0, 0, 50, 20, 100, 0) }, refs);
                    case 5: s = TraceCurves.ArcTangent(l1, l2, TraceCurveBy.Radius, 50); break;
                    case 6: return Tuple.Create(new List<TraceElement> { TraceElement.NewClothoid(0, 0, 100, 0, 50, 50) }, refs);
                    case 7: s = TraceClothoids.CurveClothoidLines(l1, l2, 50, 40, 40); break;
                    case 8: s = TraceClothoids.ClothoidClothoidLines(l1, l2, 50); break;
                    case 9: s = TraceClothoids.ClothoidLineClothoid(c1, TraceRef.Arc(200, 0, 40, 0, Math.PI, 200, 40), 25, 30); break;
                    case 10: s = TraceClothoids.ClothoidClothoidCurves(c1, c2); break;
                    case 11: s = TraceClothoids.ClothoidBetweenCurves(TraceRef.Arc(0, 0, 100, -Math.PI / 2, Math.PI / 2, 87, 50), TraceRef.Arc(49, 0, 50, -Math.PI / 2, Math.PI / 2, 84, -35)); break;
                    case 12: s = TraceClothoids.ClothoidLineCurve(TraceRef.Line(0, 0, 200, 0, 90, 0), TraceRef.Arc(150, 51, 50, Math.PI, 2 * Math.PI, 150, 1)); break;
                    case 13: s = TraceClothoids.ClothoidLineEndPoint(TraceRef.Line(0, 0, 100, 0, 90, 0), 160, 20); refs.Add(TraceElement.NewLine(0, 0, 100, 100)); break;
                }
                if (s == null) return null;
                if (s.Ref1 != null) refs.Add(s.Ref1);
                if (s.Ref2 != null) refs.Add(s.Ref2);
                return Tuple.Create(s.New, refs);
            }
            catch (TraceException) { return null; }
        }

        public static Bitmap Icon(int i, int w, int h)
        {
            var bmp = new Bitmap(w, h);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Previews.Background);
                var d = Demo(i);
                if (d != null) Previews.DrawTrace(g, new Rectangle(0, 0, w, h), d.Item1, d.Item2, null, null, 4);
            }
            return bmp;
        }
    }

    /// <summary>Qué pide el cuadro de un elemento aislado al cerrarse (P-4: se cierra, la orden lo hace y se vuelve a abrir).</summary>
    public enum TraceFormAction { Cancel, Ok, Apply, PickOrigin, PickAzimuth, PickLength, Previous, Next }

    /// <summary>Valores del cuadro de un elemento aislado.</summary>
    public sealed class TraceFormState
    {
        public TraceKind Kind;
        public double X, Y, Azimuth, Length, Radius, Re, Rs, A;

        public TraceFormState Clone() { return (TraceFormState)MemberwiseClone(); }

        /// <summary>El elemento con estos datos (lanza <see cref="TraceException"/> si no valen).</summary>
        public TraceElement Build()
        {
            if (Kind == TraceKind.Line) return TraceBuild.Line(X, Y, Azimuth, Length);
            if (Kind == TraceKind.Arc) return TraceBuild.ArcByLength(X, Y, Azimuth, Radius, Length);
            return TraceBuild.Clothoid(X, Y, Azimuth, Re, Rs, A);
        }

        /// <summary>*Invertir* (RF-1): origen = final, azimut + 200 gon y radios con el signo cambiado.</summary>
        public void Invert()
        {
            var e = Build().Reversed();
            X = e.X; Y = e.Y; Azimuth = e.Azimuth; Radius = e.Radius; Re = e.Re; Rs = e.Rs;
        }
    }

    /// <summary>
    /// Cuadros «Recta», «Curva circular» y «Clotoide» (spec 056, RF-15): campos de el programa de referencia, «&lt;» para designar el origen, el azimut o la
    /// longitud, recálculo al confirmar cada campo con Intro, *Aplicar*, *Detalles…* e *Invertir*, con el elemento dibujado.
    /// </summary>
    public class TraceElementForm : Form
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly TraceFormState _s;
        readonly Dictionary<string, TextBox> _box = new Dictionary<string, TextBox>();
        readonly Label _error = new Label();
        readonly Panel _view = new Panel();
        readonly Button _ok, _apply, _details, _invert;
        public TraceFormAction Action = TraceFormAction.Cancel;
        public TraceFormState State { get { return _s; } }

        static string Title(TraceKind k) { return k == TraceKind.Line ? "Recta" : k == TraceKind.Arc ? "Curva Circular" : "Clotoide"; }

        readonly bool _inGroup, _lockStart;

        public TraceElementForm(TraceFormState state) : this(state, false, false) { }

        /// <summary>
        /// Con <paramref name="inGroup"/> (cuadros <c>_ag</c> de el programa de referencia, spec 057) el cuadro se abre desde la lista «Alineaciones»: sin «&lt;» ni
        /// *Aplicar* y con *Anterior…/Siguiente…*. Con <paramref name="lockStart"/> el origen y el azimut son los del final del anterior.
        /// </summary>
        public TraceElementForm(TraceFormState state, bool inGroup, bool lockStart)
        {
            _inGroup = inGroup; _lockStart = lockStart;
            _s = state.Clone();
            Text = Title(_s.Kind);
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowIcon = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(600, 424);
            KeyPreview = true;

            int y = 12;
            var grp = new GroupBox { Text = "Coordenadas del origen", Left = 10, Top = y, Width = 290, Height = 82 };
            Controls.Add(grp);
            AddField(grp, "X", "X", 10, 22, false, null);
            AddField(grp, "Y", "Y", 10, 50, false, null);
            var pickO = new Button { Text = "<", Left = 250, Top = 34, Width = 28, Height = 26 };
            pickO.Click += (s, e) => Close(TraceFormAction.PickOrigin);
            if (!_inGroup) grp.Controls.Add(pickO);
            y += 92;
            var par = new GroupBox { Text = "Parámetros", Left = 10, Top = y, Width = 290, Height = _s.Kind == TraceKind.Line ? 82 : _s.Kind == TraceKind.Arc ? 194 : 222 };
            Controls.Add(par);
            int py = 22;
            AddField(par, "Az", "Azimut", 10, py, false, TraceFormAction.PickAzimuth); py += 28;
            if (_s.Kind == TraceKind.Line) AddField(par, "L", "Longitud", 10, py, false, TraceFormAction.PickLength);
            else if (_s.Kind == TraceKind.Arc)
            {
                AddField(par, "R", "Radio", 10, py, false, null); py += 28;
                AddField(par, "L", "Longitud", 10, py, false, TraceFormAction.PickLength); py += 28;
                AddField(par, "Arc", "Arco (gon)", 10, py, false, null); py += 28;
                AddField(par, "AzS", "Az. Salida", 10, py, true, null);
            }
            else
            {
                AddField(par, "Re", "Radio Entrada", 10, py, false, null); py += 28;
                AddField(par, "Rs", "Radio Salida", 10, py, false, null); py += 28;
                AddField(par, "A", "Parámetro", 10, py, false, null); py += 28;
                AddField(par, "L", "Longitud", 10, py, false, null); py += 28;
                AddField(par, "AzS", "Azimut Salida", 10, py, true, null);
            }
            y += par.Height + 8;
            _error.SetBounds(10, y, 290, 34); _error.ForeColor = Color.Firebrick;
            Controls.Add(_error);

            _view.SetBounds(312, 12, 276, 330);
            _view.BackColor = Previews.Background;
            _view.Paint += (s, e) => PaintView(e.Graphics);
            Controls.Add(_view);
            var note = new Label { Text = "Radio + = a derechas, 0 = infinito. Acepte cada valor con Intro.", Left = 312, Top = 346, Width = 276, Height = 34, ForeColor = Color.DimGray };
            Controls.Add(note);

            _ok = Btn("Aceptar", 10, () => Close(TraceFormAction.Ok));
            _apply = _inGroup ? Btn("Anterior...", 100, () => Close(TraceFormAction.Previous)) : Btn("Aplicar", 100, () => Close(TraceFormAction.Apply));
            if (_inGroup) Btn("Siguiente...", 410, () => Close(TraceFormAction.Next));
            _details = Btn("Detalles...", 190, ShowDetails);
            _invert = Btn("Invertir", 280, Invert);
            var cancel = Btn("Cancelar", 500, () => Close(TraceFormAction.Cancel));
            CancelButton = cancel;
            Fill();
        }

        Button Btn(string text, int x, Action a)
        {
            var b = new Button { Text = text, Left = x, Top = ClientSize.Height - 36, Width = 86, Height = 28 };
            b.Click += (s, e) => a();
            Controls.Add(b);
            return b;
        }

        void AddField(Control parent, string key, string label, int x, int y, bool readOnly, TraceFormAction? pick)
        {
            parent.Controls.Add(new Label { Text = label, Left = x, Top = y + 3, Width = 100 });
            if (_lockStart && (key == "X" || key == "Y" || key == "Az")) readOnly = true;
            var tb = new TextBox { Left = x + 104, Top = y, Width = 128, ReadOnly = readOnly, TabStop = !readOnly };
            tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(key); } };
            tb.Leave += (s, e) => Commit(key);
            parent.Controls.Add(tb);
            _box[key] = tb;
            if (pick.HasValue && !_inGroup)
            {
                var b = new Button { Text = "<", Left = x + 240, Top = y - 1, Width = 28, Height = 24 };
                var act = pick.Value;
                b.Click += (s, e) => Close(act);
                parent.Controls.Add(b);
            }
        }

        static string Fmt(double v) { return v.ToString("0.######", Inv); }

        static bool TryParse(string t, out double v)
        {
            return double.TryParse((t ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);
        }

        void Fill()
        {
            _box["X"].Text = Fmt(_s.X); _box["Y"].Text = Fmt(_s.Y); _box["Az"].Text = Fmt(_s.Azimuth);
            if (_box.ContainsKey("L")) _box["L"].Text = Fmt(_s.Length);
            if (_s.Kind == TraceKind.Arc)
            {
                _box["R"].Text = Fmt(_s.Radius);
                double arc = _s.Radius == 0 ? 0 : AxisMath.RadToGon(_s.Length / Math.Abs(_s.Radius));
                _box["Arc"].Text = Fmt(arc);
                _box["AzS"].Text = Fmt(AxisMath.NormGon(_s.Azimuth + Math.Sign(_s.Radius) * arc));
            }
            if (_s.Kind == TraceKind.Clothoid)
            {
                _box["Re"].Text = Fmt(_s.Re); _box["Rs"].Text = Fmt(_s.Rs); _box["A"].Text = Fmt(_s.A);
                double l = _s.A * _s.A * Math.Abs(Curv(_s.Rs) - Curv(_s.Re));
                _s.Length = l;
                _box["L"].Text = Fmt(l);
                double turn = AxisMath.RadToGon(l * (Curv(_s.Re) + Curv(_s.Rs)) / 2);
                _box["AzS"].Text = Fmt(AxisMath.NormGon(_s.Azimuth + turn));
            }
            Validate2();
        }

        static double Curv(double r) { return r == 0 ? 0 : 1 / r; }

        /// <summary>Confirma un campo y recalcula los que dependen de él (RF-3).</summary>
        void Commit(string key)
        {
            double v;
            if (!TryParse(_box[key].Text, out v)) { _error.Text = "Valor no válido en «" + key + "»."; return; }
            switch (key)
            {
                case "X": _s.X = v; break;
                case "Y": _s.Y = v; break;
                case "Az": _s.Azimuth = AxisMath.NormGon(v); break;
                case "R": _s.Length = TraceBuild.ArcLengthKeepingAngle(_s.Radius, _s.Length, v); _s.Radius = v; break;
                case "Arc": _s.Length = Math.Abs(_s.Radius) * AxisMath.GonToRad(v); break;
                case "Re": _s.Re = v; break;
                case "Rs": _s.Rs = v; break;
                case "A": _s.A = v; break;
                case "L":
                    if (_s.Kind == TraceKind.Clothoid)
                    {
                        try { _s.A = TraceBuild.ClothoidParameter(_s.Re, _s.Rs, v); } catch (TraceException ex) { _error.Text = ex.Message; return; }
                    }
                    else _s.Length = v;
                    break;
            }
            Fill();
        }

        TraceElement _element;

        void Validate2()
        {
            try { _element = _s.Build(); _error.Text = ""; }
            catch (TraceException ex) { _element = null; _error.Text = ex.Message; }
            bool ok = _element != null;
            if (_ok != null) { _ok.Enabled = ok; _apply.Enabled = ok; _details.Enabled = ok; _invert.Enabled = ok && !_inGroup; }
            _view.Invalidate();
        }

        void PaintView(Graphics g)
        {
            g.Clear(Previews.Background);
            if (_element == null) return;
            double ex, ey; _element.EndPoint(out ex, out ey);
            var P = Previews.DrawTrace(g, new Rectangle(0, 0, _view.Width, _view.Height - 40), new[] { _element }, null,
                new[] { Tuple.Create("Origen", _element.X, _element.Y), Tuple.Create("Final", ex, ey) });
            using (var f = new Font("Segoe UI", 8f))
            using (var b = new SolidBrush(Color.FromArgb(205, 215, 225)))
                g.DrawString(TraceCurves_Report(_element), f, b, 8, _view.Height - 34);
        }

        static string TraceCurves_Report(TraceElement e)
        {
            string s = e.Kind == TraceKind.Line ? "Recta" : e.Kind == TraceKind.Arc ? "Curva R=" + Fmt(Math.Abs(e.Radius)) : "Clotoide A=" + Fmt(e.A);
            return s + " L=" + e.Length.ToString("0.###", Inv) + "  Az " + e.Azimuth.ToString("0.####", Inv) + " → " + e.EndAzimuth.ToString("0.####", Inv) + " gon";
        }

        void ShowDetails()
        {
            if (_element == null) return;
            using (var f = new TraceDetailsForm(_element)) f.ShowDialog(this);
        }

        void Invert()
        {
            try { _s.Invert(); Fill(); } catch (TraceException ex) { _error.Text = ex.Message; }
        }

        void Close(TraceFormAction a)
        {
            if (a == TraceFormAction.Ok || a == TraceFormAction.Apply || a == TraceFormAction.Previous || a == TraceFormAction.Next)
            {
                foreach (var k in _box.Keys.ToList()) if (!_box[k].ReadOnly && _box[k].Focused) Commit(k);
                if (_element == null) return;
            }
            Action = a;
            DialogResult = a == TraceFormAction.Cancel ? DialogResult.Cancel : DialogResult.OK;
            Close();
        }

        /// <summary>Para la sonda: el cuadro pintado (fuera de la pantalla).</summary>
        public Bitmap Snapshot()
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-4000, -4000);
            Show();
            Application.DoEvents();
            var bmp = new Bitmap(Width, Height);
            DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
            Hide();
            return bmp;
        }
    }

    /// <summary>*Detalles* de recta, curva o clotoide (RF-2): la tabla de magnitudes y el dibujo con los puntos.</summary>
    public class TraceDetailsForm : Form
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly TraceElement _e;
        readonly List<TraceDetail> _d;

        public TraceDetailsForm(TraceElement e)
        {
            _e = e; _d = TraceDetails.Of(e);
            Text = "Detalles de " + (e.Kind == TraceKind.Line ? "Recta" : e.Kind == TraceKind.Arc ? "Curva" : "Clotoide");
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowIcon = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(700, 420);
            var list = new ListView { View = View.Details, FullRowSelect = true, Left = 10, Top = 10, Width = 380, Height = 360, HeaderStyle = ColumnHeaderStyle.Nonclickable };
            list.Columns.Add("", 50); list.Columns.Add("", 170); list.Columns.Add("Valor", 150);
            foreach (var d in _d)
            {
                string v = d.IsPoint ? d.X.ToString("0.000", Inv) + " / " + d.Y.ToString("0.000", Inv) : d.IsAngle ? d.Value.ToString("0.000000", Inv) + " g" : d.Value.ToString("0.000", Inv);
                list.Items.Add(new ListViewItem(new[] { d.Name, d.Description, v }));
            }
            Controls.Add(list);
            var view = new Panel { Left = 400, Top = 10, Width = 290, Height = 360, BackColor = Previews.Background };
            view.Paint += (s, ev) =>
            {
                ev.Graphics.Clear(Previews.Background);
                Previews.DrawTrace(ev.Graphics, new Rectangle(0, 0, view.Width, view.Height), new[] { _e }, null,
                    _d.Where(d => d.IsPoint).Select(d => Tuple.Create(d.Name, d.X, d.Y)).ToList());
            };
            Controls.Add(view);
            var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Left = 600, Top = 382, Width = 90, Height = 28 };
            Controls.Add(ok);
            AcceptButton = ok; CancelButton = ok;
        }

        /// <summary>Para la sonda.</summary>
        public Bitmap Snapshot()
        {
            StartPosition = FormStartPosition.Manual; Location = new Point(-4000, -4000);
            Show(); Application.DoEvents();
            var bmp = new Bitmap(Width, Height);
            DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
            Hide();
            return bmp;
        }
    }

    /// <summary>Cuadro «Tipo de Curva» (D-4): hasta 4 soluciones dibujadas, *Automático* (la de los puntos de designación), *Aceptar* y *Anular*.</summary>
    public class TraceSolutionsForm : Form
    {
        readonly List<TraceSolution> _sol;
        readonly List<TraceElement> _refs;
        readonly List<Panel> _panels = new List<Panel>();
        readonly Button _ok;
        public int Chosen = -1;

        public TraceSolutionsForm(IList<TraceSolution> solutions, IList<TraceElement> refs)
        {
            _sol = solutions.Take(4).ToList(); _refs = refs.ToList();
            Text = "Tipo de Curva";
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowIcon = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(520, 460);
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                var p = new Panel { Left = 10 + (i % 2) * 255, Top = 10 + (i / 2) * 200, Width = 245, Height = 190, BackColor = Previews.Background, Enabled = i < _sol.Count };
                p.Paint += (s, e) => PaintSolution(e.Graphics, p, k);
                p.Click += (s, e) => { Chosen = k; _ok.Enabled = true; foreach (var q in _panels) q.Invalidate(); };
                Controls.Add(p); _panels.Add(p);
            }
            var auto = new Button { Text = "Automático", Left = 10, Top = 420, Width = 100, Height = 28 };
            auto.Click += (s, e) => { Chosen = 0; DialogResult = DialogResult.OK; Close(); };
            _ok = new Button { Text = "Aceptar", Left = 320, Top = 420, Width = 90, Height = 28, Enabled = false, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Anular", Left = 420, Top = 420, Width = 90, Height = 28, DialogResult = DialogResult.Cancel };
            Controls.Add(auto); Controls.Add(_ok); Controls.Add(cancel);
            CancelButton = cancel;
        }

        void PaintSolution(Graphics g, Panel p, int i)
        {
            g.Clear(Previews.Background);
            if (i >= _sol.Count) return;
            var s = _sol[i];
            var refs = new List<TraceElement>(_refs);
            Previews.DrawTrace(g, new Rectangle(0, 0, p.Width, p.Height), s.New, refs, null, null, 14);
            if (i == Chosen) using (var pen = new Pen(Previews.TrMark, 3)) g.DrawRectangle(pen, 1, 1, p.Width - 3, p.Height - 3);
            using (var f = new Font("Segoe UI", 8f))
            using (var b = new SolidBrush(Color.FromArgb(205, 215, 225)))
                g.DrawString((i == 0 ? "Automática · " : "") + s.Message, f, b, 6, p.Height - 18);
        }

        /// <summary>Para la sonda.</summary>
        public Bitmap Snapshot()
        {
            StartPosition = FormStartPosition.Manual; Location = new Point(-4000, -4000);
            Show(); Application.DoEvents();
            var bmp = new Bitmap(Width, Height);
            DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
            Hide();
            return bmp;
        }
    }

    /// <summary>Paleta *Dibujar Alineaciones* (RF-16): los 14 procedimientos con su icono y *Configuración…*.</summary>
    public class TracePaletteForm : Form
    {
        readonly ListView _list = new ListView();
        public string ChosenCommand;
        /// <summary>Abre la configuración (la pone la orden: necesita el CAD para el cuadro de opciones).</summary>
        public Action EditConfig;

        public TracePaletteForm(int selected)
        {
            Text = "Dibujar Alineaciones";
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowIcon = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(430, 560);
            var images = new ImageList { ImageSize = new Size(64, 40), ColorDepth = ColorDepth.Depth32Bit };
            for (int i = 0; i < TraceProcedures.All.Length; i++) images.Images.Add(TraceProcedures.Icon(i, 64, 40));
            _list.SetBounds(10, 10, 410, 500);
            _list.View = View.Details; _list.HeaderStyle = ColumnHeaderStyle.None; _list.FullRowSelect = true; _list.MultiSelect = false;
            _list.SmallImageList = images;
            _list.Columns.Add("", 380);
            for (int i = 0; i < TraceProcedures.All.Length; i++) _list.Items.Add(new ListViewItem(TraceProcedures.All[i][0], i));
            if (selected >= 0 && selected < _list.Items.Count) _list.Items[selected].Selected = true;
            _list.DoubleClick += (s, e) => Accept();
            Controls.Add(_list);
            var cfg = new Button { Text = "Configuración...", Left = 10, Top = 520, Width = 120, Height = 28 };
            cfg.Click += (s, e) => EditConfig?.Invoke();
            var ok = new Button { Text = "Aceptar", Left = 240, Top = 520, Width = 86, Height = 28 };
            ok.Click += (s, e) => Accept();
            var cancel = new Button { Text = "Cancelar", Left = 334, Top = 520, Width = 86, Height = 28, DialogResult = DialogResult.Cancel };
            Controls.Add(cfg); Controls.Add(ok); Controls.Add(cancel);
            CancelButton = cancel;
        }

        public int ChosenIndex { get { return _list.SelectedIndices.Count == 0 ? -1 : _list.SelectedIndices[0]; } }

        void Accept()
        {
            int i = ChosenIndex;
            if (i < 0) return;
            ChosenCommand = TraceProcedures.All[i][1];
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>Para la sonda.</summary>
        public Bitmap Snapshot()
        {
            StartPosition = FormStartPosition.Manual; Location = new Point(-4000, -4000);
            Show(); Application.DoEvents();
            var bmp = new Bitmap(Width, Height);
            DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
            Hide();
            return bmp;
        }
    }
}
