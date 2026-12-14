using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Tabla «Pks a Generar» de el programa de referencia (spec 037a, RF-8; Funciones_probadas §48.1): grupos de PK inicial, PK final, intervalo y esviaje, con Insertar, Editar,
    /// Borrar, Leer y Grabar (fichero <c>.TED</c>). La lógica (validación y expansión) es la de <see cref="SkewGroups"/>; aquí solo se muestra y se edita la lista.
    /// </summary>
    public class SkewGroupsForm : Form
    {
        readonly ListView _list = new ListView();
        readonly Label _msg = new Label { AutoSize = false, Height = 20, Dock = DockStyle.Bottom, ForeColor = Color.Firebrick };
        readonly List<SkewGroup> _groups;

        /// <summary>Los grupos tal como quedan al aceptar.</summary>
        public List<SkewGroup> Result { get { return _groups; } }

        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        public SkewGroupsForm(IEnumerable<SkewGroup> start)
        {
            _groups = (start ?? new SkewGroup[0]).Select(g => new SkewGroup(g.PkStart, g.PkEnd, g.Interval, g.Skew)).ToList();
            Text = "Pks a generar (perfiles esviados)";
            Width = 560; Height = 380;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);

            _list.View = View.Details; _list.FullRowSelect = true; _list.GridLines = true; _list.HideSelection = false; _list.MultiSelect = false;
            _list.Dock = DockStyle.Fill; _list.Font = new Font("Consolas", 9f);
            foreach (string h in new[] { "Pk Inicial", "Pk Final", "Intervalo", "Esviaje (gon)" })
                _list.Columns.Add(h, 105, HorizontalAlignment.Right);
            _list.DoubleClick += (s, e) => EditSelected();

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 112, FlowDirection = FlowDirection.TopDown, Padding = new Padding(4, 6, 4, 4) };
            buttons.Controls.Add(MakeButton("Insertar…", (s, e) => Insert()));
            buttons.Controls.Add(MakeButton("Editar…", (s, e) => EditSelected()));
            buttons.Controls.Add(MakeButton("Borrar", (s, e) => DeleteSelected()));
            buttons.Controls.Add(MakeButton("Leer…", (s, e) => Load()));
            buttons.Controls.Add(MakeButton("Grabar…", (s, e) => Save()));

            var ok = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, Width = 90 };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6, 4, 6, 2) };
            bottom.Controls.Add(cancel); bottom.Controls.Add(ok);
            AcceptButton = ok; CancelButton = cancel;
            ok.Click += (s, e) => { string err = SkewGroups.Validate(_groups); if (err != null) { _msg.Text = err; DialogResult = DialogResult.None; } };

            Controls.Add(_list); Controls.Add(buttons); Controls.Add(_msg); Controls.Add(bottom);
            Fill();
        }

        static Button MakeButton(string text, EventHandler click)
        {
            var b = new Button { Text = text, Width = 96, Height = 26 };
            b.Click += click;
            return b;
        }

        void Fill()
        {
            _list.Items.Clear();
            foreach (var g in _groups)
                _list.Items.Add(new ListViewItem(new[] { N(g.PkStart), N(g.PkEnd), N(g.Interval), N(g.Skew) }));
            _msg.Text = "";
        }

        int Selected { get { return _list.SelectedIndices.Count == 0 ? -1 : _list.SelectedIndices[0]; } }

        void Insert()
        {
            var g = SkewGroupEditForm.Ask(null);
            if (g == null) return;
            _groups.Add(g);
            Fill();
            _list.Items[_groups.Count - 1].Selected = true;
        }

        void EditSelected()
        {
            int i = Selected;
            if (i < 0) { _msg.Text = "Seleccione un grupo."; return; }
            var g = SkewGroupEditForm.Ask(_groups[i]);
            if (g == null) return;
            _groups[i] = g;
            Fill();
            _list.Items[i].Selected = true;
        }

        void DeleteSelected()
        {
            int i = Selected;
            if (i < 0) { _msg.Text = "Seleccione un grupo."; return; }
            _groups.RemoveAt(i);
            Fill();
        }

        void Load()
        {
            using (var dlg = new OpenFileDialog { Filter = "Fichero de Pks esviados (*.ted)|*.ted|Todos los ficheros|*.*", Title = "Leer Pks esviados" })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try { _groups.Clear(); _groups.AddRange(TedFile.Read(dlg.FileName)); Fill(); }
                catch (Exception ex) { _msg.Text = ex.Message; }
            }
        }

        void Save()
        {
            string err = SkewGroups.Validate(_groups);
            if (err != null) { _msg.Text = err; return; }
            using (var dlg = new SaveFileDialog { Filter = "Fichero de Pks esviados (*.ted)|*.ted", Title = "Grabar Pks esviados", DefaultExt = "ted", OverwritePrompt = true })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try { TedFile.Write(_groups, dlg.FileName, true); _msg.Text = ""; }
                catch (Exception ex) { _msg.Text = ex.Message; }
            }
        }

        /// <summary>Muestra la tabla y devuelve el texto de una línea de la lista aceptada, o null si se anula.</summary>
        public static string Edit(string text)
        {
            List<SkewGroup> start;
            try { start = SkewGroups.ParseText(text); } catch (FormatException) { start = new List<SkewGroup>(); }
            using (var f = new SkewGroupsForm(start))
            {
                if (Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(null, f, false) != DialogResult.OK) return null;
                return SkewGroups.FormatText(f.Result);
            }
        }
    }

    /// <summary>Cuadro «Perfiles Esviados» de el programa de referencia: Pk Inicial, Pk Final, Intervalo y Esviaje de un grupo (RF-8, RF-5).</summary>
    public class SkewGroupEditForm : Form
    {
        readonly TextBox _a = new TextBox(), _b = new TextBox(), _i = new TextBox(), _s = new TextBox();
        readonly Label _msg = new Label { AutoSize = false, Height = 20, Dock = DockStyle.Bottom, ForeColor = Color.Firebrick };
        SkewGroup _result;

        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        SkewGroupEditForm(SkewGroup g)
        {
            Text = "Perfiles esviados";
            Width = 300; Height = 230;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(10, 10, 10, 0) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            int r = 0;
            foreach (var pair in new[] { Tuple.Create("Pk inicial", _a), Tuple.Create("Pk final", _b), Tuple.Create("Intervalo", _i), Tuple.Create("Esviaje (−100 a 100 gon)", _s) })
            {
                grid.Controls.Add(new Label { Text = pair.Item1, AutoSize = true, Anchor = AnchorStyles.Left }, 0, r);
                pair.Item2.Dock = DockStyle.Fill;
                grid.Controls.Add(pair.Item2, 1, r++);
            }
            if (g != null) { _a.Text = N(g.PkStart); _b.Text = N(g.PkEnd); _i.Text = N(g.Interval); _s.Text = N(g.Skew); }
            else { _a.Text = "0"; _b.Text = "100"; _i.Text = "10"; _s.Text = "0"; }
            var ok = new Button { Text = "Aceptar", Width = 90 };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6, 4, 6, 2) };
            bottom.Controls.Add(cancel); bottom.Controls.Add(ok);
            AcceptButton = ok; CancelButton = cancel;
            ok.Click += (s, e) => Accept();
            Controls.Add(grid); Controls.Add(_msg); Controls.Add(bottom);
        }

        void Accept()
        {
            double a, b, i, s;
            if (!RoadText.TryParseNumber(_a.Text.Trim(), out a) || !RoadText.TryParseNumber(_b.Text.Trim(), out b)) { _msg.Text = "ERROR: Pks incorrectos"; return; }
            if (!RoadText.TryParseNumber(_i.Text.Trim(), out i)) { _msg.Text = "ERROR: Intervalo incorrecto"; return; }
            if (!RoadText.TryParseNumber(_s.Text.Trim(), out s)) { _msg.Text = "ERROR: Esviaje incorrecto"; return; }
            var g = new SkewGroup(a, b, i, s);
            string err = SkewGroups.Validate(new[] { g });
            if (err != null) { _msg.Text = err; return; }
            _result = g;
            DialogResult = DialogResult.OK;
        }

        /// <summary>Pide un grupo (parte del dado, si lo hay); null si se anula.</summary>
        public static SkewGroup Ask(SkewGroup start)
        {
            using (var f = new SkewGroupEditForm(start))
            {
                if (f.ShowDialog() != DialogResult.OK) return null;
                return f._result;
            }
        }
    }
}
