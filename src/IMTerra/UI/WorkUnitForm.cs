using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>
    /// Cuadro de unidades de obra de una entidad o de una capa (spec 032c, RF-10): lista de unidades (la primera es la principal) con Añadir, Editar, Borrar y «Hacer principal».
    /// La lógica es la de <see cref="WorkUnitAssignment"/>; aquí solo se muestra y se recoge.
    /// </summary>
    public class WorkUnitForm : Form
    {
        readonly List<WorkUnitUse> _uses = new List<WorkUnitUse>();
        readonly PriceBase _prices;
        readonly ListView _list = new ListView();
        readonly Label _msg = new Label { AutoSize = false, Height = 22, Dock = DockStyle.Bottom, ForeColor = Color.Firebrick };

        /// <summary>La asignación al aceptar (null si no queda ninguna unidad).</summary>
        public WorkUnitAssignment Result { get; private set; }

        public WorkUnitForm(string title, WorkUnitAssignment start, PriceBase prices)
        {
            _prices = prices;
            if (start != null) foreach (var u in start.All()) _uses.Add(u.Clone());
            Text = title;
            Width = 720; Height = 380;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);

            _list.View = View.Details; _list.FullRowSelect = true; _list.GridLines = true; _list.HideSelection = false; _list.MultiSelect = false; _list.Dock = DockStyle.Fill;
            foreach (var h in new[] { Tuple.Create("", 24), Tuple.Create("Código", 90), Tuple.Create("Medición", 100), Tuple.Create("Densidad", 70), Tuple.Create("Dotación", 70), Tuple.Create("Descripción", 320) })
                _list.Columns.Add(h.Item1, h.Item2);
            _list.DoubleClick += (s, e) => EditSelected();

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 130, FlowDirection = FlowDirection.TopDown, Padding = new Padding(4, 6, 4, 4) };
            buttons.Controls.Add(MakeButton("Añadir…", (s, e) => AddUse()));
            buttons.Controls.Add(MakeButton("Editar…", (s, e) => EditSelected()));
            buttons.Controls.Add(MakeButton("Borrar", (s, e) => DeleteSelected()));
            buttons.Controls.Add(MakeButton("Hacer principal", (s, e) => MakePrincipal()));

            var ok = new Button { Text = "Aceptar", Width = 90 };
            var clear = new Button { Text = "Quitar todas", Width = 100 };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6, 4, 6, 2) };
            bottom.Controls.Add(cancel); bottom.Controls.Add(ok); bottom.Controls.Add(clear);
            AcceptButton = ok; CancelButton = cancel;
            ok.Click += (s, e) => Accept();
            clear.Click += (s, e) => { _uses.Clear(); Fill(); };

            Controls.Add(_list); Controls.Add(buttons); Controls.Add(_msg); Controls.Add(bottom);
            Fill();
        }

        static Button MakeButton(string text, EventHandler click)
        {
            var b = new Button { Text = text, Width = 116, Height = 26 };
            b.Click += click;
            return b;
        }

        int Selected { get { return _list.SelectedIndices.Count == 0 ? -1 : _list.SelectedIndices[0]; } }

        void Fill(int select = -1)
        {
            _list.Items.Clear();
            for (int i = 0; i < _uses.Count; i++)
            {
                var u = _uses[i];
                var c = _prices == null ? null : _prices.Find(u.Code);
                _list.Items.Add(new ListViewItem(new[] { i == 0 ? "★" : "", u.Code, MeasureText(u.Measure), u.Density.ToString("0.###", CultureInfo.CurrentCulture), u.Dotation.ToString("0.###", CultureInfo.CurrentCulture), c == null ? "(no está en la base)" : c.Summary }));
            }
            if (select >= 0 && select < _list.Items.Count) _list.Items[select].Selected = true;
            _msg.Text = _uses.Count == 0 ? "Sin unidades de obra." : "★ = unidad principal; el resto son complementarias.";
            _msg.ForeColor = Color.DimGray;
        }

        public static string MeasureText(WorkUnitMeasure m)
        {
            switch (m)
            {
                case WorkUnitMeasure.Volume: return "Volumen";
                case WorkUnitMeasure.TopSurface: return "Superficie superior";
                case WorkUnitMeasure.BottomSurface: return "Superficie inferior";
                case WorkUnitMeasure.Length: return "Longitud";
                default: return "Unidad";
            }
        }

        void AddUse()
        {
            var u = WorkUnitUseForm.Ask(null, _prices);
            if (u == null) return;
            _uses.Add(u);
            Fill(_uses.Count - 1);
        }

        void EditSelected()
        {
            int i = Selected;
            if (i < 0) { _msg.ForeColor = Color.Firebrick; _msg.Text = "Seleccione una unidad."; return; }
            var u = WorkUnitUseForm.Ask(_uses[i], _prices);
            if (u == null) return;
            _uses[i] = u;
            Fill(i);
        }

        void DeleteSelected()
        {
            int i = Selected;
            if (i < 0) { _msg.ForeColor = Color.Firebrick; _msg.Text = "Seleccione una unidad."; return; }
            _uses.RemoveAt(i);
            Fill();
        }

        void MakePrincipal()
        {
            int i = Selected;
            if (i < 0) { _msg.ForeColor = Color.Firebrick; _msg.Text = "Seleccione una unidad."; return; }
            var u = _uses[i]; _uses.RemoveAt(i); _uses.Insert(0, u);
            Fill(0);
        }

        void Accept()
        {
            var a = new WorkUnitAssignment();
            foreach (var u in _uses) { if (a.Principal == null) a.Principal = u; else a.Complementary.Add(u); }
            try { a.Validate(); }
            catch (ArgumentException ex) { _msg.ForeColor = Color.Firebrick; _msg.Text = ex.Message; return; }
            Result = a.IsEmpty ? null : a;
            DialogResult = DialogResult.OK;
        }

        /// <summary>Muestra el cuadro; true si se acepta (<see cref="Result"/> puede ser null: quitar las unidades).</summary>
        public static bool Edit(string title, ref WorkUnitAssignment assignment, PriceBase prices)
        {
            using (var f = new WorkUnitForm(title, assignment, prices))
            {
                if (Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(null, f, false) != DialogResult.OK) return false;
                assignment = f.Result;
                return true;
            }
        }
    }

    /// <summary>Cuadro de una unidad: código (con buscador en la base), medición, densidad y dotación.</summary>
    public class WorkUnitUseForm : Form
    {
        readonly PriceBase _prices;
        readonly TextBox _code = new TextBox(), _den = new TextBox(), _dot = new TextBox();
        readonly ComboBox _measure = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly Label _info = new Label { AutoSize = false, Height = 36, Dock = DockStyle.Bottom, ForeColor = Color.DimGray };
        readonly Label _msg = new Label { AutoSize = false, Height = 20, Dock = DockStyle.Bottom, ForeColor = Color.Firebrick };
        WorkUnitUse _result;

        WorkUnitUseForm(WorkUnitUse u, PriceBase prices)
        {
            _prices = prices;
            Text = "Unidad de obra";
            Width = 460; Height = 280;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);
            foreach (WorkUnitMeasure m in Enum.GetValues(typeof(WorkUnitMeasure))) _measure.Items.Add(WorkUnitForm.MeasureText(m));
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 4, Padding = new Padding(10, 10, 10, 0) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            grid.Controls.Add(new Label { Text = "Código", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            _code.Dock = DockStyle.Fill; grid.Controls.Add(_code, 1, 0);
            var search = new Button { Text = "Buscar…", Width = 80, Enabled = prices != null };
            search.Click += (s, e) => { string c = WorkUnitSearchForm.Ask(_prices, _code.Text); if (c != null) { _code.Text = c; ShowInfo(); } };
            grid.Controls.Add(search, 2, 0);
            grid.Controls.Add(new Label { Text = "Medición", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
            _measure.Dock = DockStyle.Fill; grid.Controls.Add(_measure, 1, 1);
            grid.Controls.Add(new Label { Text = "Densidad", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
            _den.Dock = DockStyle.Fill; grid.Controls.Add(_den, 1, 2);
            grid.Controls.Add(new Label { Text = "Dotación", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 3);
            _dot.Dock = DockStyle.Fill; grid.Controls.Add(_dot, 1, 3);
            if (u != null) { _code.Text = u.Code; _measure.SelectedIndex = (int)u.Measure; _den.Text = u.Density.ToString("0.######", CultureInfo.CurrentCulture); _dot.Text = u.Dotation.ToString("0.######", CultureInfo.CurrentCulture); }
            else { _measure.SelectedIndex = 0; _den.Text = "1"; _dot.Text = "1"; }
            _code.Leave += (s, e) => ShowInfo();
            var ok = new Button { Text = "Aceptar", Width = 90 };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6, 4, 6, 2) };
            bottom.Controls.Add(cancel); bottom.Controls.Add(ok);
            AcceptButton = ok; CancelButton = cancel;
            ok.Click += (s, e) => Accept();
            Controls.Add(grid); Controls.Add(_info); Controls.Add(_msg); Controls.Add(bottom);
            ShowInfo();
        }

        void ShowInfo()
        {
            var c = _prices == null ? null : _prices.Find(_code.Text);
            _info.Text = c == null ? (_prices == null ? "Sin base de precios: el código se escribe a mano." : (_code.Text.Trim().Length == 0 ? "" : "El código no está en la base de precios.")) : c.Summary + " — " + c.Unit + " — " + c.Price.ToString("0.##", CultureInfo.CurrentCulture) + " €/" + c.Unit;
        }

        void Accept()
        {
            double den, dot;
            if (!RoadText.TryParseNumber(_den.Text.Trim(), out den) || !RoadText.TryParseNumber(_dot.Text.Trim(), out dot)) { _msg.Text = "La densidad y la dotación deben ser números."; return; }
            var u = new WorkUnitUse(_code.Text.Trim(), (WorkUnitMeasure)_measure.SelectedIndex, den, dot);
            try { new WorkUnitAssignment { Principal = u }.Validate(); }
            catch (ArgumentException ex) { _msg.Text = ex.Message; return; }
            _result = u;
            DialogResult = DialogResult.OK;
        }

        /// <summary>Pide una unidad (parte de la dada, si la hay); null si se anula.</summary>
        public static WorkUnitUse Ask(WorkUnitUse start, PriceBase prices)
        {
            using (var f = new WorkUnitUseForm(start, prices))
            {
                if (f.ShowDialog() != DialogResult.OK) return null;
                return f._result;
            }
        }
    }

    /// <summary>Buscador de unidades de obra en la base de precios (por código o texto).</summary>
    public class WorkUnitSearchForm : Form
    {
        readonly PriceBase _prices;
        readonly TextBox _text = new TextBox { Dock = DockStyle.Top };
        readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, Font = new Font("Consolas", 9f) };
        readonly List<PriceConcept> _found = new List<PriceConcept>();
        string _result;

        WorkUnitSearchForm(PriceBase prices, string initial)
        {
            _prices = prices;
            Text = "Unidades de obra";
            Width = 640; Height = 420;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            Font = new Font("Segoe UI", 9f);
            var ok = new Button { Text = "Aceptar", Width = 90 };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6, 4, 6, 2) };
            bottom.Controls.Add(cancel); bottom.Controls.Add(ok);
            AcceptButton = ok; CancelButton = cancel;
            ok.Click += (s, e) => Choose();
            _list.DoubleClick += (s, e) => Choose();
            _text.TextChanged += (s, e) => Search();
            Controls.Add(_list); Controls.Add(_text); Controls.Add(bottom);
            _text.Text = initial ?? "";
            Search();
        }

        void Search()
        {
            _list.Items.Clear(); _found.Clear();
            foreach (var c in _prices.Search(_text.Text, 300)) { _found.Add(c); _list.Items.Add(c.Code.PadRight(12) + c.Unit.PadRight(5) + c.Summary); }
        }

        void Choose()
        {
            if (_list.SelectedIndex < 0) return;
            _result = _found[_list.SelectedIndex].Code;
            DialogResult = DialogResult.OK;
        }

        /// <summary>Muestra el buscador; devuelve el código elegido o null.</summary>
        public static string Ask(PriceBase prices, string initial)
        {
            if (prices == null) return null;
            using (var f = new WorkUnitSearchForm(prices, initial))
                return f.ShowDialog() == DialogResult.OK ? f._result : null;
        }
    }
}
