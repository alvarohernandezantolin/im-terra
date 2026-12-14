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
    /// Cuadro de capas de firme de la sección tipo (spec 032b1, RF-9): elige un vector, edita sus capas (nombre, material, espesor) y aplica una sección del catálogo
    /// (<c>firmes.cat</c>). La lógica es la de <see cref="PavementLayersModel"/>; aquí solo se muestra y se recogen los datos.
    /// </summary>
    public class PavementLayersForm : Form
    {
        readonly PavementLayersModel _model;
        readonly FirmCatalog _catalog;
        readonly MaterialLibrary _library;
        readonly ComboBox _vectors = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        readonly ListView _list = new ListView();
        readonly ComboBox _codes = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        readonly Label _status = new Label { AutoSize = false, Height = 38, Dock = DockStyle.Bottom, ForeColor = Color.Firebrick };
        readonly List<int[]> _map = new List<int[]>(); // (lado, índice) de cada elemento de _vectors

        readonly PriceBase _prices;

        public PavementLayersForm(PavementLayersModel model, FirmCatalog catalog, MaterialLibrary library, PriceBase prices = null)
        {
            _model = model; _catalog = catalog; _library = library; _prices = prices;
            Text = "Capas de firme de la sección tipo";
            Width = 720; Height = 470;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);

            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < _model.VectorCount(side); i++) { _map.Add(new[] { side, i }); _vectors.Items.Add(_model.Label(side, i)); }
            var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 34, ColumnCount = 2, Padding = new Padding(8, 6, 8, 0) };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70)); top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.Controls.Add(new Label { Text = "Vector", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            top.Controls.Add(_vectors, 1, 0);

            _list.View = View.Details; _list.FullRowSelect = true; _list.GridLines = true; _list.HideSelection = false; _list.MultiSelect = false; _list.Dock = DockStyle.Fill;
            _list.Columns.Add("Capa", 180); _list.Columns.Add("Material", 80); _list.Columns.Add("Espesor (m)", 90, HorizontalAlignment.Right); _list.Columns.Add("Unidad de obra", 110);
            _list.DoubleClick += (s, e) => EditSelected();

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 112, FlowDirection = FlowDirection.TopDown, Padding = new Padding(4, 6, 4, 4) };
            buttons.Controls.Add(MakeButton("Añadir…", (s, e) => AddLayer()));
            buttons.Controls.Add(MakeButton("Editar…", (s, e) => EditSelected()));
            buttons.Controls.Add(MakeButton("Borrar", (s, e) => DeleteSelected()));
            buttons.Controls.Add(MakeButton("Subir", (s, e) => MoveSelected(-1)));
            buttons.Controls.Add(MakeButton("Bajar", (s, e) => MoveSelected(1)));
            buttons.Controls.Add(MakeButton("Unidades de obra…", (s, e) => EditWorkUnits()));

            var cat = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, Padding = new Padding(8, 4, 8, 0) };
            if (_catalog != null)
            {
                foreach (var s in _catalog.Sections) _codes.Items.Add(s.Code);
                if (_codes.Items.Count > 0) _codes.SelectedIndex = 0;
                cat.Controls.Add(new Label { Text = "Catálogo", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
                cat.Controls.Add(_codes);
                cat.Controls.Add(MakeButton("A este vector", (s, e) => ApplyCatalog(false), 110));
                cat.Controls.Add(MakeButton("A todos los carriles", (s, e) => ApplyCatalog(true), 140));
            }
            else cat.Controls.Add(new Label { Text = "Sin catálogo de firmes (firmes.cat): las capas se definen a mano.", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(0, 6, 0, 0) });

            var ok = new Button { Text = "Aceptar", Width = 90 };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6, 4, 6, 2) };
            bottom.Controls.Add(cancel); bottom.Controls.Add(ok);
            AcceptButton = ok; CancelButton = cancel;
            ok.Click += (s, e) => { string err = _model.Check(); if (err != null) _status.Text = err; else DialogResult = DialogResult.OK; };

            Controls.Add(_list); Controls.Add(buttons); Controls.Add(top); Controls.Add(_status); Controls.Add(cat); Controls.Add(bottom);
            _vectors.SelectedIndexChanged += (s, e) => Fill();
            if (_vectors.Items.Count > 0) _vectors.SelectedIndex = 0;
        }

        static Button MakeButton(string text, EventHandler click, int width = 96)
        {
            var b = new Button { Text = text, Width = width, Height = 26 };
            b.Click += click;
            return b;
        }

        int[] Current { get { return _vectors.SelectedIndex < 0 ? null : _map[_vectors.SelectedIndex]; } }
        int Selected { get { return _list.SelectedIndices.Count == 0 ? -1 : _list.SelectedIndices[0]; } }

        void Fill(int select = -1)
        {
            _list.Items.Clear();
            var c = Current;
            if (c == null) return;
            foreach (var l in _model.Layers(c[0], c[1]))
                _list.Items.Add(new ListViewItem(new[] { l.Name, l.Material, l.Thickness.ToString("0.###", CultureInfo.CurrentCulture), WorkUnitText(l.Assignment) }));
            if (select >= 0 && select < _list.Items.Count) _list.Items[select].Selected = true;
            string err = _model.Check();
            _status.ForeColor = err == null ? Color.DimGray : Color.Firebrick;
            _status.Text = err ?? "Suma de las capas de este vector: " + _model.Sum(c[0], c[1]).ToString("0.###", CultureInfo.CurrentCulture) + " m de " + _model.Section.FirmThickness.ToString("0.###", CultureInfo.CurrentCulture) + " m de firme.";
        }

        /// <summary>Texto de la columna «Unidad de obra»: la principal y cuántas complementarias hay.</summary>
        static string WorkUnitText(WorkUnitAssignment a)
        {
            if (a == null || a.Principal == null) return "";
            return a.Principal.Code + (a.Complementary.Count > 0 ? " +" + a.Complementary.Count : "");
        }

        void EditWorkUnits()
        {
            var c = Current; int i = Selected;
            if (c == null || i < 0) { _status.Text = "Seleccione una capa."; return; }
            var a = _model.GetAssignment(c[0], c[1], i);
            if (!WorkUnitForm.Edit("Unidades de obra de la capa «" + _model.Layers(c[0], c[1])[i].Name + "»", ref a, _prices)) return;
            try { _model.SetAssignment(c[0], c[1], i, a); }
            catch (ArgumentException ex) { _status.Text = ex.Message; return; }
            Fill(i);
        }

        void AddLayer()
        {
            var c = Current; if (c == null) return;
            var l = PavementLayerEditForm.Ask(null, _library);
            if (l == null) return;
            _model.Add(c[0], c[1], l);
            Fill(_list.Items.Count);
        }

        void EditSelected()
        {
            var c = Current; int i = Selected;
            if (c == null || i < 0) { _status.Text = "Seleccione una capa."; return; }
            var l = PavementLayerEditForm.Ask(_model.Layers(c[0], c[1])[i], _library);
            if (l == null) return;
            _model.Replace(c[0], c[1], i, l);
            Fill(i);
        }

        void DeleteSelected()
        {
            var c = Current; int i = Selected;
            if (c == null || i < 0) { _status.Text = "Seleccione una capa."; return; }
            _model.Remove(c[0], c[1], i);
            Fill();
        }

        void MoveSelected(int dir)
        {
            var c = Current; int i = Selected;
            if (c == null || i < 0) { _status.Text = "Seleccione una capa."; return; }
            Fill(_model.Move(c[0], c[1], i, dir));
        }

        void ApplyCatalog(bool allLanes)
        {
            var c = Current;
            if (c == null || _codes.SelectedItem == null) return;
            string code = (string)_codes.SelectedItem;
            var warnings = allLanes ? _model.ApplyCatalogToKind(_catalog, _library, code, PlatformKind.Lane) : _model.ApplyCatalog(_catalog, _library, code, c[0], c[1]);
            Fill();
            if (warnings.Count > 0) { _status.ForeColor = Color.DarkOrange; _status.Text = string.Join(" ", warnings.Take(2)); }
        }

        /// <summary>Muestra el cuadro sobre el modelo; true si se acepta (el modelo ya tiene las capas editadas).</summary>
        public static bool Edit(PavementLayersModel model, FirmCatalog catalog, MaterialLibrary library, PriceBase prices = null)
        {
            using (var f = new PavementLayersForm(model, catalog, library, prices))
                return Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(null, f, false) == DialogResult.OK;
        }
    }

    /// <summary>Cuadro de una capa: nombre, material (de la librería, si hay) y espesor.</summary>
    public class PavementLayerEditForm : Form
    {
        readonly TextBox _name = new TextBox(), _thick = new TextBox();
        readonly ComboBox _mat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
        readonly MaterialLibrary _lib;
        readonly Label _msg = new Label { AutoSize = false, Height = 20, Dock = DockStyle.Bottom, ForeColor = Color.Firebrick };
        PavementLayer _result;

        PavementLayerEditForm(PavementLayer l, MaterialLibrary lib)
        {
            _lib = lib;
            Text = "Capa de firme";
            Width = 340; Height = 220;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowIcon = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Font = new Font("Segoe UI", 9f);
            if (lib != null) foreach (var m in lib.Items) _mat.Items.Add(m.Code);
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(10, 10, 10, 0) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            int r = 0;
            foreach (var pair in new[] { Tuple.Create("Nombre", (Control)_name), Tuple.Create("Material (abreviatura)", (Control)_mat), Tuple.Create("Espesor (m)", (Control)_thick) })
            {
                grid.Controls.Add(new Label { Text = pair.Item1, AutoSize = true, Anchor = AnchorStyles.Left }, 0, r);
                pair.Item2.Dock = DockStyle.Fill;
                grid.Controls.Add(pair.Item2, 1, r++);
            }
            _mat.SelectedIndexChanged += (s, e) => { var m = _lib == null ? null : _lib.FindByCode(_mat.Text); if (m != null && _name.Text.Length == 0) _name.Text = m.Name; };
            if (l != null) { _name.Text = l.Name; _mat.Text = l.Material; _thick.Text = l.Thickness.ToString("0.###", CultureInfo.CurrentCulture); }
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
            double th;
            if (!RoadText.TryParseNumber(_thick.Text.Trim(), out th) || !(th > 0)) { _msg.Text = "El espesor debe ser un número positivo."; return; }
            if (string.IsNullOrWhiteSpace(_mat.Text)) { _msg.Text = "Indique el material."; return; }
            string name = _name.Text.Trim().Length == 0 ? _mat.Text.Trim() : _name.Text.Trim();
            var l = new PavementLayer(name, _mat.Text.Trim(), th);
            try
            {
                var test = new TypicalSection { FirmThickness = Math.Max(th, 1e-6) };
                test.Left.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 1 });
                test.Left[0].Layers.Add(l);
                PavementCheck.Validate(test);
            }
            catch (ArgumentException ex) { _msg.Text = ex.Message; return; }
            _result = l;
            DialogResult = DialogResult.OK;
        }

        /// <summary>Pide una capa (parte de la dada, si la hay); null si se anula.</summary>
        public static PavementLayer Ask(PavementLayer start, MaterialLibrary lib)
        {
            using (var f = new PavementLayerEditForm(start, lib))
            {
                if (f.ShowDialog() != DialogResult.OK) return null;
                return f._result;
            }
        }
    }
}
