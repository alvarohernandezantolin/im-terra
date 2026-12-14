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
    /// Cuadro «Definición de Líneas Eléctricas» (spec 064c, RF-6; §86): K, distancia mínima, cadena de aisladores y la tabla de apoyos (Nombre, PK, Altura,
    /// Ángulo, Tipo) con <i>Insertar</i>, <i>Designar &lt;</i> y <i>Borrar</i>; <i>Verificar</i> y <i>Dibujar</i> dejan el cuadro abierto; <i>Aceptar</i>
    /// devuelve OK para guardar el <c>.CTN</c>. Vista previa del perfil con los apoyos y la catenaria (en rojo, lo que no cumple). Lo que toca el dibujo
    /// llega como funciones desde la orden, así que el cuadro no sabe nada del CAD.
    /// </summary>
    public class CatenaryForm : Form
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly TextBox _k = new TextBox { Width = 90 }, _min = new TextBox { Width = 90 }, _ins = new TextBox { Width = 90 };
        readonly DataGridView _grid = new DataGridView();
        readonly Panel _preview = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(33, 40, 48) };
        readonly Label _msg = new Label { AutoSize = false, Height = 22, Dock = DockStyle.Bottom, ForeColor = Color.Firebrick, Padding = new Padding(6, 3, 0, 0) };
        readonly IList<LonPoint> _terrain;
        readonly LonCatenaryOptions _opt;
        readonly Func<Form, double?> _pickPk;
        readonly Func<CatenaryDoc, string> _draw;
        readonly Action<ListingTable> _showErrors;
        readonly Func<LonCatenaryOptions, bool> _editOptions;
        bool _loading;

        /// <summary>La definición tal como queda en el cuadro (válida tras <see cref="TryRead"/>).</summary>
        public CatenaryDoc Result { get; private set; }

        public CatenaryForm(CatenaryDoc start, IList<LonPoint> terrain, LonCatenaryOptions options, string file,
            Func<Form, double?> pickPk, Func<CatenaryDoc, string> draw, Action<ListingTable> showErrors, Func<LonCatenaryOptions, bool> editOptions)
        {
            _terrain = terrain ?? new List<LonPoint>(); _opt = options ?? new LonCatenaryOptions();
            _pickPk = pickPk; _draw = draw; _showErrors = showErrors; _editOptions = editOptions;
            Text = "Definición de Líneas Eléctricas" + (string.IsNullOrEmpty(file) ? "" : " - " + System.IO.Path.GetFileName(file));
            Width = 900; Height = 560;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; ShowIcon = false;
            Font = new Font("Segoe UI", 9f);

            var left = new Panel { Dock = DockStyle.Left, Width = 430 };
            var pars = new TableLayoutPanel { Dock = DockStyle.Top, Height = 96, ColumnCount = 2, RowCount = 3, Padding = new Padding(8, 8, 8, 0) };
            pars.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220)); pars.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            AddPar(pars, 0, "Parámetro (K)", _k); AddPar(pars, 1, "Distancia mínima al terreno", _min); AddPar(pars, 2, "Longitud cadena aisladores", _ins);
            foreach (var t in new[] { _k, _min, _ins }) t.TextChanged += (s, e) => Changed();

            _grid.Dock = DockStyle.Fill; _grid.AllowUserToAddRows = false; _grid.AllowUserToResizeRows = false; _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; _grid.MultiSelect = false;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre", HeaderText = "Nombre", MaxInputLength = CatenaryFile.NameSize - 1 });
            foreach (string h in new[] { "PK", "Altura", "Ángulo" })
                _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = h, HeaderText = h, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            var tipo = new DataGridViewComboBoxColumn { Name = "Tipo", HeaderText = "Tipo", FlatStyle = FlatStyle.Flat };
            tipo.Items.AddRange("Amarre", "Suspensión");
            _grid.Columns.Add(tipo);
            _grid.CellValueChanged += (s, e) => Changed();
            _grid.CurrentCellDirtyStateChanged += (s, e) => { if (_grid.IsCurrentCellDirty && _grid.CurrentCell is DataGridViewComboBoxCell) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            _grid.DataError += (s, e) => { e.ThrowException = false; };
            var box = new GroupBox { Text = "Datos de Apoyos", Dock = DockStyle.Fill, Padding = new Padding(6) };
            box.Controls.Add(_grid);

            var rowButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, Padding = new Padding(6, 4, 6, 0) };
            var bIns = new Button { Text = "Insertar", AutoSize = true };
            var bPick = new Button { Text = "Designar <", AutoSize = true, Enabled = pickPk != null };
            var bDel = new Button { Text = "Borrar", AutoSize = true };
            var bOpt = new Button { Text = "Opciones…", AutoSize = true, Enabled = editOptions != null };
            bIns.Click += (s, e) => AddSupport(0);
            bPick.Click += (s, e) => PickSupport();
            bDel.Click += (s, e) => { if (_grid.CurrentRow != null) { _grid.Rows.Remove(_grid.CurrentRow); Changed(); } };
            bOpt.Click += (s, e) => { if (_editOptions(_opt)) Changed(); };
            rowButtons.Controls.AddRange(new Control[] { bIns, bPick, bDel, bOpt });

            left.Controls.Add(box); left.Controls.Add(rowButtons); left.Controls.Add(pars);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "Anular", DialogResult = DialogResult.Cancel, Width = 90 };
            var ok = new Button { Text = "Aceptar", Width = 90 };
            var verify = new Button { Text = "Verificar", Width = 90 };
            var bDraw = new Button { Text = "Dibujar", Width = 90, Enabled = draw != null };
            ok.Click += (s, e) => { if (TryRead()) { DialogResult = DialogResult.OK; Close(); } };
            verify.Click += (s, e) => Verify(true);
            bDraw.Click += (s, e) => Draw();
            buttons.Controls.AddRange(new Control[] { cancel, ok, verify, bDraw });
            CancelButton = cancel;

            _preview.Paint += (s, e) => PaintPreview(e.Graphics, _preview.ClientRectangle);
            _preview.Resize += (s, e) => _preview.Invalidate();
            typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_preview, true, null);

            Controls.Add(_preview); Controls.Add(left); Controls.Add(_msg); Controls.Add(buttons);
            LoadDoc(start ?? new CatenaryDoc { K = _opt.K, MinClearance = _opt.MinClearance, Insulator = _opt.Insulator });
        }

        static void AddPar(TableLayoutPanel p, int row, string label, TextBox box)
        {
            p.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, row);
            p.Controls.Add(box, 1, row);
        }

        static string F(double v) { return v.ToString("0.000", Inv); }

        static bool Parse(object o, out double v)
        {
            return double.TryParse(Convert.ToString(o, Inv)?.Trim().Replace(',', '.') ?? "", NumberStyles.Float, Inv, out v);
        }

        int _header = 1;

        void LoadDoc(CatenaryDoc d)
        {
            _loading = true;
            _header = d.Header;
            _k.Text = F(d.K); _min.Text = F(d.MinClearance); _ins.Text = F(d.Insulator);
            _grid.Rows.Clear();
            foreach (var s in d.Supports) _grid.Rows.Add(s.Name, F(s.Pk), F(s.Height), F(s.Angle), s.Suspension ? "Suspensión" : "Amarre");
            _loading = false;
            Changed();
        }

        /// <summary>Lee el cuadro en <see cref="Result"/>; si algo no vale, lo dice abajo y devuelve false.</summary>
        public bool TryRead()
        {
            _msg.Text = "";
            double k, min, ins;
            if (!Parse(_k.Text, out k) || k <= 0) return Bad("El parámetro K debe ser un número positivo.");
            if (!Parse(_min.Text, out min) || min < 0) return Bad("La distancia mínima al terreno debe ser un número no negativo.");
            if (!Parse(_ins.Text, out ins) || ins < 0) return Bad("La longitud de la cadena de aisladores debe ser un número no negativo.");
            var d = new CatenaryDoc { Header = _header, K = k, MinClearance = min, Insulator = ins };
            foreach (DataGridViewRow r in _grid.Rows)
            {
                string name = Convert.ToString(r.Cells[0].Value, Inv) ?? "";
                double pk, h, a;
                if (name.Length > CatenaryFile.NameSize - 1) return Bad("El nombre «" + name + "» tiene más de " + (CatenaryFile.NameSize - 1) + " caracteres.");
                if (!Parse(r.Cells[1].Value, out pk)) return Bad("El PK del apoyo «" + name + "» no es un número.");
                if (!Parse(r.Cells[2].Value, out h) || h < 0) return Bad("La altura del apoyo «" + name + "» debe ser un número no negativo.");
                if (!Parse(r.Cells[3].Value, out a)) a = 0;
                d.Supports.Add(new CatenarySupport { Name = name, Pk = pk, Height = h, Angle = a, Suspension = Convert.ToString(r.Cells[4].Value, Inv) == "Suspensión" });
            }
            Result = d;
            return true;
        }

        bool Bad(string m) { _msg.ForeColor = Color.Firebrick; _msg.Text = m; return false; }

        void AddSupport(double pk)
        {
            var cur = TryRead() ? Result.Supports : new List<CatenarySupport>();
            _grid.Rows.Add(Catenary.NextName(cur), F(pk), F(_opt.Height), F(0), "Amarre");
            _grid.CurrentCell = _grid.Rows[_grid.Rows.Count - 1].Cells[1];
            Changed();
        }

        void PickSupport()
        {
            double? pk = _pickPk(this);
            if (pk.HasValue) AddSupport(pk.Value);
        }

        CatenaryLine _line;
        List<CatenaryError> _errors;

        void Changed()
        {
            if (_loading) return;
            _line = null; _errors = null;
            if (TryRead())
            {
                _line = Catenary.Build(Result, _terrain, _opt.Step);
                _errors = Catenary.Verify(_line, _terrain, Result.MinClearance);
                _msg.Text = string.Join(" ", _line.Warnings);
                _msg.ForeColor = _line.Warnings.Count > 0 ? Color.DarkGoldenrod : Color.Firebrick;
            }
            _preview.Invalidate();
        }

        /// <summary>Verificar: el aviso de el programa de referencia si se cumple; si no, la lista «Catenaria. Errores de distancia». Devuelve si se cumple.</summary>
        bool Verify(bool okMessage)
        {
            Changed();
            if (_line == null) return false;
            if (_line.Supports.Count < 2 || _line.Points.Count == 0) { MessageBox.Show(this, string.Join("\n", _line.Warnings), "Catenaria", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
            if (_errors.Count == 0)
            {
                if (okMessage) MessageBox.Show(this, "Se cumple el requisito de distancia mínima al terreno", "Catenaria", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return true;
            }
            if (_showErrors != null) _showErrors(Catenary.ErrorTable(_errors));
            return false;
        }

        void Draw()
        {
            Verify(false);
            if (_line == null || _line.Points.Count == 0) return;
            string m = _draw(Result);
            _msg.ForeColor = Color.DarkGreen;
            _msg.Text = m ?? "";
        }

        void PaintPreview(Graphics g, Rectangle r)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Previews.DrawCatenary(g, r, _terrain, _line, _errors);
            using (var f = new Font("Segoe UI", 8.5f))
            {
                string s = _line == null ? "Revise los datos del cuadro." : _line.Supports.Count + " apoyos; "
                    + (_line.Points.Count == 0 ? "sin catenaria (hacen falta dos apoyos sobre el perfil en PK distintos)"
                       : _errors == null || _errors.Count == 0 ? "se cumple la distancia mínima al terreno" : _errors.Count + " puntos por debajo de la distancia mínima (en rojo)");
                g.DrawString(s, f, Brushes.White, r.Left + 8, r.Bottom - 22);
            }
        }
    }
}
