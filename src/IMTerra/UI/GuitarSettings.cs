using System;
using System.ComponentModel;
using System.Drawing.Design;

namespace IMTerra.UI
{
    /// <summary>Selector de una guitarra: un fichero <c>.ITGTR</c> o un <c>.GTR</c> de el programa de referencia (también se puede escribir el nombre de una plantilla: simple, REF, Doster, Dosras, colombia, chile).</summary>
    public class GuitarOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new System.Windows.Forms.OpenFileDialog { Filter = "Guitarra (*.itgtr;*.gtr)|*.itgtr;*.gtr|Todos los ficheros|*.*", Title = "Guitarra" })
                return dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dlg.FileName : value;
        }
    }
}
