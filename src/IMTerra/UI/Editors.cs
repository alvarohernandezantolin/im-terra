using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.Design;
using IMTerra.Cad;
using IMTerra.Core;

namespace IMTerra.UI
{
    /// <summary>Desplegable con las capas del dibujo (se puede escribir una nueva).</summary>
    public class LayerNameEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) => UITypeEditorEditStyle.DropDown;

        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            var svc = (IWindowsFormsEditorService)provider.GetService(typeof(IWindowsFormsEditorService));
            if (svc == null) return value;
            var lb = new ListBox { BorderStyle = BorderStyle.None, Height = 220 };
            foreach (var n in CadUtil.LayerNames()) lb.Items.Add(n);
            lb.SelectedItem = value as string;
            lb.Click += (s, e) => svc.CloseDropDown();
            svc.DropDownControl(lb);
            return lb.SelectedItem as string ?? value;
        }
    }

    /// <summary>Lista de capas con casillas; el valor es "capa1,capa2,...".</summary>
    public class LayerListEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) => UITypeEditorEditStyle.DropDown;

        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            var svc = (IWindowsFormsEditorService)provider.GetService(typeof(IWindowsFormsEditorService));
            if (svc == null) return value;
            var selected = new HashSet<string>(SplitLayers(value as string), StringComparer.OrdinalIgnoreCase);
            var cl = new CheckedListBox { BorderStyle = BorderStyle.None, Height = 260, CheckOnClick = true };
            foreach (var n in CadUtil.LayerNames()) cl.Items.Add(n, selected.Contains(n));
            svc.DropDownControl(cl);
            return string.Join(",", cl.CheckedItems.Cast<string>());
        }

        public static List<string> SplitLayers(string s)
            => (s ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
    }

    /// <summary>Selector de fichero de superficie.</summary>
    public class SurfaceFileEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) => UITypeEditorEditStyle.Modal;

        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = SurfaceIO.OpenFilter, Title = "Superficie o malla" })
            {
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
            }
        }
    }

    /// <summary>Selector de fichero de paleta (.plm) de los mapas del terreno.</summary>
    public class PaletteFileEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) => UITypeEditorEditStyle.Modal;

        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Paleta de colores (*.plm)|*.plm|Todos los ficheros|*.*", Title = "Paleta de colores" })
            {
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
            }
        }
    }
}
