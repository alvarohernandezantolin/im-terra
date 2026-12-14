using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Cuadro «Analizar Puntos» (spec 063, RF-6; <c>analizarpk</c> de el programa de referencia, §82): lista de PK con Designar&lt; (sobre el perfil), Cambiar, Borrar,
    /// Borrar Todo, Leer…, Grabar… e Intervalo. Intro en el campo PK añade el PK, como en el programa de referencia. Con Designar&lt; el cuadro se cierra con
    /// <see cref="PickRequested"/> y la orden lo vuelve a abrir con el PK designado.
    /// </summary>
    public class GradeAnalyzeForm : Form
    {
        readonly ListBox _list = new ListBox();
        readonly TextBox _pk = new TextBox(), _int = new TextBox();
        readonly CheckBox _useInt = new CheckBox { Text = "Intervalo" };
        readonly Label _err = new Label { ForeColor = Color.Firebrick };
        readonly double _start, _end;

        public readonly List<double> Pks;
        public bool PickRequested { get; private set; }
        public bool UseInterval { get { return _useInt.Checked; } }
        public double Interval { get { double v; return TraceUi.TryParse(_int.Text, out v) ? v : 0; } }

        public GradeAnalyzeForm(IEnumerable<double> pks, double start, double end, GradeAnalyzeOptions o)
        {
            _start = start; _end = end;
            Pks = (pks ?? Enumerable.Empty<double>()).ToList();
            TraceUi.Setup(this, "Analizar Puntos", 430, 330);
            var gPk = new GroupBox { Text = "PK's", Left = 10, Top = 8, Width = 270, Height = 112 };
            AddBtn(gPk, "Designar <", 10, 22, () => { PickRequested = true; DialogResult = DialogResult.Retry; Close(); });
            AddBtn(gPk, "Cambiar", 140, 22, Change);
            AddBtn(gPk, "Borrar", 10, 52, () => { if (_list.SelectedIndex >= 0) { Pks.RemoveAt(_list.SelectedIndex); Refill(); } });
            AddBtn(gPk, "Borrar Todo", 140, 52, () => { Pks.Clear(); Refill(); });
            gPk.Controls.Add(new Label { Text = "PK", Left = 12, Top = 85, Width = 30 });
            _pk.SetBounds(50, 82, 200, 23); gPk.Controls.Add(_pk);
            _pk.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Add(); } };
            Controls.Add(gPk);
            var gFile = new GroupBox { Text = "Ficheros", Left = 10, Top = 124, Width = 270, Height = 54 };
            AddBtn(gFile, "Leer...", 10, 20, Read);
            AddBtn(gFile, "Grabar...", 140, 20, Write);
            Controls.Add(gFile);
            _useInt.SetBounds(12, 188, 80, 22); _useInt.Checked = o.UseInterval; Controls.Add(_useInt);
            _int.SetBounds(96, 187, 184, 23); _int.Text = o.Interval.ToString("0.###", TraceUi.Inv); Controls.Add(_int);
            Controls.Add(new Label { Text = "PK's", Left = 292, Top = 8, Width = 120 });
            _list.SetBounds(292, 26, 126, 186); Controls.Add(_list);
            _list.SelectedIndexChanged += (s, e) => { if (_list.SelectedIndex >= 0) _pk.Text = Pks[_list.SelectedIndex].ToString("0.000", TraceUi.Inv); };
            _err.SetBounds(10, 220, 410, 34); Controls.Add(_err);
            var ok = TraceUi.Btn(this, "Aceptar", 140, 262, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 240, 262, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            CancelButton = cancel;
            Refill();
        }

        static void AddBtn(Control parent, string text, int x, int y, Action a)
        {
            var b = new Button { Text = text, Left = x, Top = y, Width = 120, Height = 26 };
            b.Click += (s, e) => a();
            parent.Controls.Add(b);
        }

        void Refill()
        {
            var sorted = Pks.Select(p => Math.Round(p, 3, MidpointRounding.AwayFromZero)).Distinct().OrderBy(p => p).ToList();
            Pks.Clear(); Pks.AddRange(sorted);
            _list.Items.Clear();
            foreach (var p in Pks) _list.Items.Add(p.ToString("0.000", TraceUi.Inv));
        }

        bool ReadPk(out double v)
        {
            _err.Text = "";
            if (!TraceUi.TryParse(_pk.Text, out v)) { _err.Text = "P.K. no válido."; return false; }
            if (v < _start - 1e-6 || v > _end + 1e-6) { _err.Text = "El P.K. está fuera de la rasante (" + _start.ToString("0.000", TraceUi.Inv) + " a " + _end.ToString("0.000", TraceUi.Inv) + ")."; return false; }
            return true;
        }

        void Add() { double v; if (ReadPk(out v)) { Pks.Add(v); Refill(); _pk.Text = ""; } }

        void Change()
        {
            double v;
            if (_list.SelectedIndex < 0 || !ReadPk(out v)) return;
            Pks[_list.SelectedIndex] = v; Refill();
        }

        void Read()
        {
            using (var dlg = new OpenFileDialog { Title = "Fichero de PK", Filter = "Texto (*.txt;*.prn;*.csv)|*.txt;*.prn;*.csv|Todos (*.*)|*.*" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var read = GradeAnalysis.ReadPks(File.ReadAllText(dlg.FileName));
                int n = read.Count(p => p >= _start - 1e-6 && p <= _end + 1e-6);
                Pks.AddRange(read.Where(p => p >= _start - 1e-6 && p <= _end + 1e-6)); Refill();
                _err.Text = n + " PK leídos" + (read.Count > n ? "; " + (read.Count - n) + " fuera de la rasante." : ".");
            }
        }

        void Write()
        {
            using (var dlg = new SaveFileDialog { Title = "Grabar los PK", Filter = "Texto (*.txt)|*.txt", DefaultExt = "txt" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(dlg.FileName, string.Join("\r\n", Pks.Select(p => p.ToString("0.000", TraceUi.Inv))) + "\r\n", new UTF8Encoding(false));
            }
        }

        void Accept()
        {
            double iv;
            if (_useInt.Checked && (!TraceUi.TryParse(_int.Text, out iv) || !(iv > 0))) { _err.Text = "El intervalo debe ser positivo."; return; }
            if (Pks.Count == 0 && !_useInt.Checked) { _err.Text = "Añada algún PK o marque el intervalo."; return; }
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }
}
