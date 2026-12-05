using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Lo que pide la librería al cerrarse: nada más, o designar un grupo nuevo o dibujar un elemento (P-3).</summary>
    public enum TraceLibraryAction { Close, NewItem, Draw }

    /// <summary>
    /// Cuadro «Librería de Alineaciones» (spec 058, RF-7; <c>libalin</c> de el programa de referencia): Categorías (*Nueva…*, *Borrar…*), Elementos (*Nuevo &lt;*,
    /// *Borrar…*) y Vista previa dibujada con *Detalles…* y *Dibujar…* (D-8). Cada cambio se guarda en el fichero al momento, como el programa de referencia.
    /// </summary>
    public class TraceLibraryForm : Form
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly TraceLibrary _lib;
        readonly System.Action _save;
        readonly ListBox _cats = new ListBox(), _items = new ListBox();
        readonly Panel _view = new Panel();
        readonly Label _msg = new Label();
        public TraceLibraryAction Action = TraceLibraryAction.Close;
        public string Category, Item, NewName;

        public TraceLibraryForm(TraceLibrary lib, System.Action save, string category, string item)
        {
            _lib = lib; _save = save;
            TraceUi.Setup(this, "Libreria de Alineaciones", 760, 400);
            Controls.Add(new Label { Text = "Categorías", Left = 10, Top = 8, Width = 200 });
            Controls.Add(new Label { Text = "Elementos", Left = 220, Top = 8, Width = 200 });
            Controls.Add(new Label { Text = "Vista Previa", Left = 430, Top = 8, Width = 200 });
            _cats.SetBounds(10, 28, 200, 260); Controls.Add(_cats);
            _items.SetBounds(220, 28, 200, 260); Controls.Add(_items);
            _view.SetBounds(430, 28, 320, 260); _view.BackColor = Previews.Background; Controls.Add(_view);
            _view.Paint += (o, e) => PaintView(e.Graphics);
            _cats.SelectedIndexChanged += (o, e) => FillItems(null);
            _items.SelectedIndexChanged += (o, e) => _view.Invalidate();
            _msg.SetBounds(10, 330, 740, 20); _msg.ForeColor = Color.Firebrick; Controls.Add(_msg);
            TraceUi.Btn(this, "Nueva...", 10, 296, 98, NewCategory);
            TraceUi.Btn(this, "Borrar...", 112, 296, 98, RemoveCategory);
            TraceUi.Btn(this, "Nuevo <", 220, 296, 98, () => { if (Cat == null) { _msg.Text = "Elija una categoría"; return; } var n = TraceUi.AskText(this, "Alineacion", "Nombre", ""); if (n == null) return; try { TraceLibrary.CheckName(n); if (Cat.Items.Any(i => string.Equals(i.Name, n.Trim(), StringComparison.OrdinalIgnoreCase))) throw new TraceException("Ya existe un elemento con ese nombre"); } catch (TraceException ex) { _msg.Text = ex.Message; return; } NewName = n.Trim(); Finish(TraceLibraryAction.NewItem); });
            TraceUi.Btn(this, "Borrar...", 322, 296, 98, RemoveItem);
            TraceUi.Btn(this, "Detalles...", 430, 296, 156, Details);
            TraceUi.Btn(this, "Dibujar...", 594, 296, 156, () => { if (Sel == null) { _msg.Text = "Elija un elemento"; return; } Finish(TraceLibraryAction.Draw); });
            var ok = TraceUi.Btn(this, "Aceptar", 660, 360, 90, () => Finish(TraceLibraryAction.Close));
            AcceptButton = ok; CancelButton = ok;
            FillCats(category);
            if (item != null) FillItems(item);
        }

        TraceLibraryCategory Cat { get { return _cats.SelectedIndex < 0 || _cats.SelectedIndex >= _lib.Categories.Count ? null : _lib.Categories[_cats.SelectedIndex]; } }
        TraceLibraryItem Sel { get { var c = Cat; return c == null || _items.SelectedIndex < 0 || _items.SelectedIndex >= c.Items.Count ? null : c.Items[_items.SelectedIndex]; } }

        void FillCats(string select)
        {
            _cats.Items.Clear();
            foreach (var c in _lib.Categories) _cats.Items.Add(c.Name);
            int i = select == null ? (_lib.Categories.Count > 0 ? 0 : -1) : _lib.Categories.FindIndex(c => string.Equals(c.Name, select, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) _cats.SelectedIndex = i; else FillItems(null);
        }

        void FillItems(string select)
        {
            _items.Items.Clear();
            var c = Cat;
            if (c != null) foreach (var it in c.Items) _items.Items.Add(it.Name);
            if (c != null && c.Items.Count > 0)
            {
                int i = select == null ? 0 : c.Items.FindIndex(it => string.Equals(it.Name, select, StringComparison.OrdinalIgnoreCase));
                _items.SelectedIndex = Math.Max(0, i);
            }
            _view.Invalidate();
        }

        void NewCategory()
        {
            var n = TraceUi.AskText(this, "Categoria", "Nombre", "");
            if (n == null) return;
            try { var c = _lib.AddCategory(n); _save(); FillCats(c.Name); _msg.Text = ""; }
            catch (Exception ex) { _msg.Text = ex.Message; }
        }

        void RemoveCategory()
        {
            var c = Cat; if (c == null) return;
            if (MessageBox.Show(this, "¿Seguro que quiere borar la categoria '" + c.Name + "'", "Libreria de Alineaciones", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { _lib.RemoveCategory(c.Name); _save(); FillCats(null); } catch (Exception ex) { _msg.Text = ex.Message; }
        }

        void RemoveItem()
        {
            var c = Cat; var it = Sel; if (it == null) return;
            if (MessageBox.Show(this, "¿Seguro que quiere borar el elmento '" + it.Name + "'\n de la categoria '" + c.Name + "'?", "Libreria de Alineaciones", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { _lib.RemoveItem(c.Name, it.Name); _save(); FillItems(null); } catch (Exception ex) { _msg.Text = ex.Message; }
        }

        void Details()
        {
            var it = Sel; if (it == null) return;
            var lines = it.Pieces.Select((p, i) => (i + 1) + ". " + (p.Kind == TraceKind.Line ? "Recta L=" + p.Length.ToString("0.000", Inv)
                : p.Kind == TraceKind.Arc ? "Curva R=" + p.Radius.ToString("0.000", Inv) + " L=" + p.Length.ToString("0.000", Inv)
                : "Clotoide Re=" + p.Re.ToString("0.000", Inv) + " Rs=" + p.Rs.ToString("0.000", Inv) + " A=" + p.A.ToString("0.000", Inv) + " L=" + p.Length.ToString("0.000", Inv)));
            MessageBox.Show(this, it.Name + " (" + it.Pieces.Count + " piezas, longitud " + it.Pieces.Sum(p => p.Length).ToString("0.000", Inv) + " m)\n\n" + string.Join("\n", lines),
                "Detalles", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void PaintView(Graphics g)
        {
            g.Clear(Previews.Background);
            var it = Sel; if (it == null) return;
            Previews.DrawTrace(g, new Rectangle(0, 0, _view.Width, _view.Height), TraceLibrary.Draw(it.Pieces, 0, 0, 100, 0));
        }

        void Finish(TraceLibraryAction a)
        {
            Action = a;
            Category = Cat == null ? null : Cat.Name;
            Item = Sel == null ? null : Sel.Name;
            DialogResult = DialogResult.OK;
            Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }

    /// <summary>Cuadro «Alineacion» para dibujar un elemento de la librería (<c>la_dibelem</c>): X, Y con *Designar &lt;*, Azimut y PK.</summary>
    public class TraceLibraryDrawForm : Form
    {
        readonly TextBox _x = new TextBox(), _y = new TextBox(), _az = new TextBox(), _pk = new TextBox();
        readonly Label _err = new Label();
        public double X, Y, Azimuth, Pk;
        public bool Pick;

        public TraceLibraryDrawForm(double x, double y, double az, double pk)
        {
            TraceUi.Setup(this, "Alineacion", 330, 220);
            var g = new GroupBox { Text = "Coordenadas del origen", Left = 10, Top = 8, Width = 310, Height = 80 };
            g.Controls.Add(new Label { Text = "X:", Left = 10, Top = 22, Width = 24 }); _x.SetBounds(36, 19, 140, 23); g.Controls.Add(_x);
            g.Controls.Add(new Label { Text = "Y:", Left = 10, Top = 50, Width = 24 }); _y.SetBounds(36, 47, 140, 23); g.Controls.Add(_y);
            var pick = new Button { Text = "Designar <", Left = 190, Top = 30, Width = 106, Height = 28 };
            pick.Click += (o, e) => { Pick = true; DialogResult = DialogResult.OK; Close(); };
            g.Controls.Add(pick); Controls.Add(g);
            Controls.Add(new Label { Text = "Azimut:", Left = 12, Top = 102, Width = 60 }); _az.SetBounds(80, 98, 140, 23); Controls.Add(_az);
            Controls.Add(new Label { Text = "PK:", Left = 12, Top = 130, Width = 60 }); _pk.SetBounds(80, 126, 140, 23); Controls.Add(_pk);
            _err.SetBounds(10, 154, 310, 18); _err.ForeColor = Color.Firebrick; Controls.Add(_err);
            var inv = CultureInfo.InvariantCulture;
            _x.Text = x.ToString("0.###", inv); _y.Text = y.ToString("0.###", inv); _az.Text = az.ToString("0.####", inv); _pk.Text = pk.ToString("0.###", inv);
            var ok = TraceUi.Btn(this, "Aceptar", 134, 182, 90, Accept);
            var cancel = TraceUi.Btn(this, "Anular", 230, 182, 90, () => { DialogResult = DialogResult.Cancel; Close(); });
            AcceptButton = ok; CancelButton = cancel;
        }

        void Accept()
        {
            if (!TraceUi.TryParse(_x.Text, out X) || !TraceUi.TryParse(_y.Text, out Y) || !TraceUi.TryParse(_az.Text, out Azimuth) || !TraceUi.TryParse(_pk.Text, out Pk))
            { _err.Text = "Valor no válido."; return; }
            DialogResult = DialogResult.OK; Close();
        }

        public Bitmap Snapshot() { return TraceUi.Snapshot(this); }
    }
}
