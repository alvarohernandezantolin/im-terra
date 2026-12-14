using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Qué pide el cuadro al comando al cerrarse: designar en el dibujo, redibujar o encuadrar un bloque.</summary>
    public enum MassAction { Close, PickFrom, PickTo, PickSite, Apply, Locate }

    /// <summary>Lo que el cuadro recuerda entre aperturas (el comando lo cierra para designar en el dibujo y lo vuelve a abrir).</summary>
    public sealed class MassFormState
    {
        public string From = "", To = "", LocateName = "";
        public int Tab;
        /// <summary>Posición designada que espera ser el vertedero o acopio nuevo.</summary>
        public bool HasPending, PendingIsDump;
        public double PendingPk, PendingOffset;
        /// <summary>Qué clase de sitio se está designando (para volver a su ficha).</summary>
        public bool PickingDump;
        public bool Changed;
    }

    /// <summary>
    /// «Diagrama de masas» (spec 044, RF-9): bloques con su volumen pendiente, listado de movimientos (Compensar, Vertedero, Acopio, Borrar, Borrar todo,
    /// Localizar, Aplicar) y las tablas de vertederos, acopios y costes. Los bloques se designan en el dibujo con el botón ⌖ (el cuadro se cierra, el comando
    /// pide el clic sobre el borde del bloque y lo vuelve a abrir) o se eligen de la lista.
    /// </summary>
    public class MassForm : Form
    {
        static readonly Color Soft = Color.FromArgb(0xF3, 0xF6, 0xF9);
        static readonly Color Muted = Color.FromArgb(0x55, 0x5F, 0x6B);
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        readonly MassProject _p;
        readonly MassFormState _s;
        readonly bool _hasAxis;
        readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };
        readonly DataGridView _blocks = Grid(), _moves = Grid(), _dumps = Grid(), _stocks = Grid(), _costs = new DataGridView { Dock = DockStyle.Fill, BackgroundColor = SystemColors.Window, AllowUserToAddRows = true, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        readonly ComboBox _from = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 }, _to = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        readonly Label _totals = new Label { AutoSize = true, ForeColor = Muted, Margin = new Padding(4, 6, 4, 4) };

        public MassAction Action = MassAction.Close;

        static DataGridView Grid()
        {
            return new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false, BackgroundColor = SystemColors.Window, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BorderStyle = BorderStyle.FixedSingle
            };
        }

        static string N(double v, int d = 3) { return v.ToString("0." + new string('0', d), CultureInfo.CurrentCulture); }

        static Button Btn(string text, EventHandler click, int w = 96)
        {
            var b = new Button { Text = text, Width = w, Height = 28, Margin = new Padding(3) };
            b.Click += click;
            return b;
        }

        public MassForm(MassProject project, MassFormState state, bool hasAxis, string title)
        {
            _p = project; _s = state; _hasAxis = hasAxis;
            Text = "Diagrama de masas — " + title;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; ShowIcon = false; ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(820, 560);
            MinimumSize = new Size(700, 480);

            // Movimientos: bloques, selección de origen y destino, listado y botones
            var page = new TabPage("Movimientos");
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(8) };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 28)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            foreach (var c in new[] { "Bloque", "Tipo", "P.K. inicial", "P.K. final", "Volumen (m³)", "Pendiente (m³)" }) _blocks.Columns.Add(c, c);
            layout.Controls.Add(_blocks, 0, 0);

            var pick = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            pick.Controls.Add(new Label { Text = "Origen:", AutoSize = true, Margin = new Padding(3, 8, 3, 3) });
            pick.Controls.Add(_from);
            pick.Controls.Add(Btn("⌖", (s, e) => Finish(MassAction.PickFrom), 30));
            pick.Controls.Add(new Label { Text = "Destino:", AutoSize = true, Margin = new Padding(14, 8, 3, 3) });
            pick.Controls.Add(_to);
            pick.Controls.Add(Btn("⌖", (s, e) => Finish(MassAction.PickTo), 30));
            layout.Controls.Add(pick, 0, 1);

            var act = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            act.Controls.Add(Btn("Compensar", (s, e) => Move("compensar")));
            act.Controls.Add(Btn("Vertedero", (s, e) => Move("vertedero")));
            act.Controls.Add(Btn("Acopio", (s, e) => Move("acopio")));
            act.Controls.Add(Btn("Borrar", (s, e) => DeleteMove()));
            act.Controls.Add(Btn("Borrar todo", (s, e) => ClearMoves()));
            act.Controls.Add(Btn("Localizar", (s, e) => { _s.LocateName = SelectedBlockName(); if (_s.LocateName.Length > 0) Finish(MassAction.Locate); }));
            act.Controls.Add(Btn("Aplicar", (s, e) => Finish(MassAction.Apply)));
            layout.Controls.Add(act, 0, 2);

            foreach (var c in new[] { "Mov.", "Origen", "Destino", "Distancia (m)", "Volumen (m³)", "Coste (€)" }) _moves.Columns.Add(c, c);
            layout.Controls.Add(_moves, 0, 3);
            layout.Controls.Add(_totals, 0, 4);
            page.Controls.Add(layout);
            _tabs.TabPages.Add(page);

            _tabs.TabPages.Add(SitePage("Vertederos", true, _dumps));
            _tabs.TabPages.Add(SitePage("Acopios", false, _stocks));

            // Costes: distancia y coste de 1 m³ por km, editables en la tabla
            var costPage = new TabPage("Costes");
            _costs.Columns.Add("Distancia", "Distancia (m)"); _costs.Columns.Add("Coste", "Coste de 1 m³ por km (€)");
            var costBox = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(8) };
            costBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); costBox.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            costBox.Controls.Add(_costs, 0, 0);
            costBox.Controls.Add(new Label { AutoSize = true, ForeColor = Muted, MaximumSize = new Size(740, 0), Text = "Se usa la tarifa del escalón más alto que no supere la distancia (sin interpolar). Para añadir una fila, escriba en la última vacía; para quitarla, selecciónela y pulse Supr. Al cerrar el cuadro se recalcula el coste de los movimientos." }, 0, 1);
            costPage.Controls.Add(costBox);
            _tabs.TabPages.Add(costPage);

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8, 8, 8, 4), BackColor = Soft };
            var close = Btn("Cerrar", (s, e) => Finish(MassAction.Close));
            bottom.Controls.Add(close);
            CancelButton = close;
            Controls.Add(_tabs);
            Controls.Add(bottom);

            FormClosing += (s, e) => ReadCosts();
            Shown += (s, e) => AfterShown();
            Refill();
            _tabs.SelectedIndex = Math.Max(0, Math.Min(_tabs.TabCount - 1, _s.Tab));
        }

        TabPage SitePage(string title, bool dump, DataGridView grid)
        {
            var page = new TabPage(title);
            foreach (var c in new[] { "Nombre", "P.K.", "Distancia (m)", dump ? "Capacidad (m³)" : "Volumen (m³)", "Disponible (m³)" }) grid.Columns.Add(c, c);
            var box = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(8) };
            box.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); box.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            box.Controls.Add(grid, 0, 0);
            var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            row.Controls.Add(Btn("Nuevo", (s, e) => EditSite(dump, null)));
            row.Controls.Add(Btn("Editar", (s, e) => { var n = SelectedName(grid); if (n != null) EditSite(dump, n); }));
            row.Controls.Add(Btn("Borrar", (s, e) => DeleteSite(dump, grid)));
            if (_hasAxis) row.Controls.Add(Btn("Designar ⌖", (s, e) => { _s.PickingDump = dump; Finish(MassAction.PickSite); }, 110));
            else row.Controls.Add(new Label { AutoSize = true, ForeColor = Muted, Margin = new Padding(8, 8, 3, 3), Text = "Indique el eje (.EJE) en ITMASAS para designar la posición en el dibujo." });
            box.Controls.Add(row, 0, 1);
            page.Controls.Add(box);
            return page;
        }

        void AfterShown()
        {
            if (!_s.HasPending) return;
            _s.HasPending = false;
            _tabs.SelectedIndex = _s.PickingDump ? 1 : 2;
            EditSite(_s.PickingDump, null, _s.PendingPk, _s.PendingOffset);
        }

        void Finish(MassAction a)
        {
            Action = a;
            _s.Tab = _tabs.SelectedIndex;
            _s.From = _from.SelectedItem as string ?? ""; _s.To = _to.SelectedItem as string ?? "";
            DialogResult = DialogResult.OK;
            Close();
        }

        // ------------------------------------------------------------------ Contenido

        void Refill()
        {
            var m = _p.Model;
            _blocks.Rows.Clear();
            foreach (var b in m.Blocks) _blocks.Rows.Add(b.Name, b.IsCut ? "Desmonte" : "Terraplén", N(b.PkStart), N(b.PkEnd), N(b.Volume), N(b.Remaining));
            _moves.Rows.Clear();
            foreach (var mv in m.Moves) _moves.Rows.Add(mv.Id, mv.From, mv.To, N(mv.Distance), N(mv.Volume), N(mv.Cost, 2));
            double vol, cost, mean; m.Totals(out vol, out cost, out mean);
            _totals.Text = "D.Transporte " + N(mean) + " m.   Volumen " + N(vol) + " m3.   Coste " + N(cost, 2) + " euros.";
            Fill(_dumps, m.Dumps); Fill(_stocks, m.Stocks);
            _costs.Rows.Clear();
            foreach (var n in m.Costs.Nodes.OrderBy(x => x[0])) _costs.Rows.Add(N(n[0]), N(n[1], 2));
            string pf = _from.SelectedItem as string ?? _s.From, pt = _to.SelectedItem as string ?? _s.To;
            _from.Items.Clear(); _to.Items.Clear();
            foreach (var b in m.Blocks) { _from.Items.Add(b.Name); _to.Items.Add(b.Name); }
            foreach (var a in m.Stocks) _from.Items.Add(a.Name);
            foreach (var d in m.Dumps) _to.Items.Add(d.Name);
            if (_from.Items.Contains(pf)) _from.SelectedItem = pf; else if (_from.Items.Count > 0) _from.SelectedIndex = 0;
            if (_to.Items.Contains(pt)) _to.SelectedItem = pt; else if (_to.Items.Count > 0) _to.SelectedIndex = 0;
        }

        static void Fill(DataGridView g, List<MassSite> sites)
        {
            g.Rows.Clear();
            foreach (var s in sites) g.Rows.Add(s.Name, N(s.Pk), N(s.Offset), N(s.Capacity), N(s.Available));
        }

        static string SelectedName(DataGridView g)
        {
            return g.SelectedRows.Count > 0 ? Convert.ToString(g.SelectedRows[0].Cells[0].Value) : null;
        }

        string SelectedBlockName()
        {
            if (_blocks.Focused && _blocks.SelectedRows.Count > 0) return Convert.ToString(_blocks.SelectedRows[0].Cells[0].Value);
            if (_moves.SelectedRows.Count > 0 && _moves.Focused)
            {
                var mv = _p.Model.Moves.FirstOrDefault(x => x.Id.ToString(Inv) == Convert.ToString(_moves.SelectedRows[0].Cells[0].Value));
                if (mv != null) return mv.FromKind == "bloque" ? mv.From : mv.To;
            }
            string f = _from.SelectedItem as string ?? "";
            return _p.Model.Blocks.Any(b => b.Name == f) ? f : (_to.SelectedItem as string ?? "");
        }

        // ------------------------------------------------------------------ Acciones

        void Fail(Exception ex)
        {
            if (ex is MassException) MessageBox.Show(this, ex.Message, "Diagrama de masas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else throw ex;
        }

        void Move(string kind)
        {
            string f = _from.SelectedItem as string, t = _to.SelectedItem as string;
            if (f == null || t == null) { MessageBox.Show(this, "Elija el origen y el destino (o designe los bloques en el dibujo con ⌖).", "Diagrama de masas"); return; }
            try
            {
                ReadCosts();
                var mv = _p.Apply(kind, f, t);
                _s.Changed = true;
                Refill();
                MessageBox.Show(this, mv.Summary, "Movimiento de tierras", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }

        void DeleteMove()
        {
            if (_moves.SelectedRows.Count == 0) return;
            int id;
            if (!int.TryParse(Convert.ToString(_moves.SelectedRows[0].Cells[0].Value), out id)) return;
            if (_p.Remove(id)) { _s.Changed = true; Refill(); }
        }

        void ClearMoves()
        {
            if (_p.Model.Moves.Count == 0) return;
            if (MessageBox.Show(this, "Se borrarán todos los movimientos. ¿Continuar?", "Diagrama de masas", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _p.Clear(); _s.Changed = true; Refill();
        }

        void DeleteSite(bool dump, DataGridView g)
        {
            string n = SelectedName(g);
            if (n == null) return;
            try { _p.Model.RemoveSite(dump, n); _s.Changed = true; Refill(); }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>Ficha de un vertedero o acopio: nombre, capacidad y posición (P.K. y distancia al eje); <paramref name="name"/> nulo = nuevo.</summary>
        void EditSite(bool dump, string name, double pk = double.NaN, double offset = double.NaN)
        {
            string kind = dump ? "vertedero" : "acopio";
            var old = name == null ? null : (dump ? _p.Model.Dumps : _p.Model.Stocks).FirstOrDefault(x => x.Name == name);
            using (var f = new Form { Text = (old == null ? "Nuevo " : "Editar ") + kind, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, ClientSize = new Size(330, 190), Font = Font })
            {
                var tName = new TextBox { Left = 150, Top = 14, Width = 160, Text = old != null ? old.Name : (dump ? "V" : "A") + ((dump ? _p.Model.Dumps : _p.Model.Stocks).Count + 1) };
                var tCap = new TextBox { Left = 150, Top = 46, Width = 160, Text = old != null ? N(old.Capacity) : "" };
                var tPk = new TextBox { Left = 150, Top = 78, Width = 160, Text = old != null ? N(old.Pk) : (double.IsNaN(pk) ? "" : N(pk)) };
                var tOff = new TextBox { Left = 150, Top = 110, Width = 160, Text = old != null ? N(old.Offset) : (double.IsNaN(offset) ? "0" : N(offset)) };
                f.Controls.Add(new Label { Left = 12, Top = 17, Width = 130, Text = "Nombre" }); f.Controls.Add(tName);
                f.Controls.Add(new Label { Left = 12, Top = 49, Width = 130, Text = dump ? "Capacidad (m³)" : "Volumen (m³)" }); f.Controls.Add(tCap);
                f.Controls.Add(new Label { Left = 12, Top = 81, Width = 130, Text = "P.K. de la proyección" }); f.Controls.Add(tPk);
                f.Controls.Add(new Label { Left = 12, Top = 113, Width = 130, Text = "Distancia al eje (m)" }); f.Controls.Add(tOff);
                var ok = new Button { Text = "Aceptar", Left = 150, Top = 148, Width = 78, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Anular", Left = 232, Top = 148, Width = 78, DialogResult = DialogResult.Cancel };
                f.Controls.Add(ok); f.Controls.Add(cancel); f.AcceptButton = ok; f.CancelButton = cancel;
                while (f.ShowDialog(this) == DialogResult.OK)
                {
                    double cap, p, o;
                    if (!Num(tCap.Text, out cap) || !Num(tPk.Text, out p) || !Num(tOff.Text, out o)) { MessageBox.Show(f, "Escriba números en la capacidad, el P.K. y la distancia.", "Diagrama de masas"); continue; }
                    try
                    {
                        if (old != null) _p.Model.RemoveSite(dump, old.Name);
                        try { _p.Model.AddSite(dump, tName.Text, p, o, cap); }
                        catch { if (old != null) { var back = _p.Model.AddSite(dump, old.Name, old.Pk, old.Offset, old.Capacity); back.Available = old.Available; } throw; }
                        _s.Changed = true; Refill();
                        return;
                    }
                    catch (Exception ex) { if (ex is MassException) MessageBox.Show(f, ex.Message, "Diagrama de masas"); else throw; }
                }
            }
        }

        static bool Num(string text, out double v)
        {
            text = (text ?? "").Trim();
            return double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out v) || double.TryParse(text.Replace(',', '.'), NumberStyles.Float, Inv, out v);
        }

        /// <summary>Pasa la tabla de costes del cuadro al modelo (si es válida) y recalcula los movimientos.</summary>
        void ReadCosts()
        {
            var nodes = new List<double[]>();
            foreach (DataGridViewRow r in _costs.Rows)
            {
                if (r.IsNewRow) continue;
                double d, c;
                if (!Num(Convert.ToString(r.Cells[0].Value), out d) || !Num(Convert.ToString(r.Cells[1].Value), out c) || d < 0 || c < 0) return;
                nodes.Add(new[] { d, c });
            }
            if (nodes.Count == 0) return;
            var cur = _p.Model.Costs.Nodes.OrderBy(x => x[0]).ToList();
            var neu = nodes.OrderBy(x => x[0]).ToList();
            bool same = cur.Count == neu.Count && cur.Zip(neu, (a, b) => Math.Abs(a[0] - b[0]) < 1e-9 && Math.Abs(a[1] - b[1]) < 1e-9).All(x => x);
            if (same) return;
            _p.Model.Costs.Nodes.Clear(); _p.Model.Costs.Nodes.AddRange(neu);
            _p.Model.Recalculate();
            _s.Changed = true;
        }

        /// <summary>Muestra el cuadro (sobre la ventana del CAD) y devuelve lo que se pide al comando.</summary>
        public static MassAction Show(MassProject p, MassFormState state, bool hasAxis, string title)
        {
            using (var f = new MassForm(p, state, hasAxis, title))
            {
                Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(null, f, false);
                return f.Action;
            }
        }
    }
}
