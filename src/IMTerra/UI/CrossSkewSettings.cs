using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Perfiles transversales esviados (spec 037a, RF-8): opciones de ITTRAESVIADOS, que se muestran en un diálogo con vista previa (Previews.For)
    // y se guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Transversales.

    /// <summary>Selector del fichero .TRE de salida.</summary>
    public class TreSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Perfiles transversales esviados de REF (*.tre)|*.tre", Title = "Guardar los perfiles transversales esviados", DefaultExt = "tre", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .TRA o .TRE (listar y dibujar admiten los dos).</summary>
    public class TraTreOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Perfiles transversales de REF (*.tra;*.tre)|*.tra;*.tre|Todos los ficheros|*.*", Title = "Transversales" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .TED de Pks esviados.</summary>
    public class TedOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Fichero de Pks esviados (*.ted)|*.ted|Todos los ficheros|*.*", Title = "Pks esviados" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Abre la tabla «Pks a Generar» (<see cref="SkewGroupsForm"/>) para editar el texto de los grupos.</summary>
    public class SkewGroupsEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            string r = SkewGroupsForm.Edit(value as string);
            return r ?? value;
        }
    }

    /// <summary>Obtener perfiles transversales esviados de un eje y una superficie a un .TRE (ITTRAESVIADOS).</summary>
    public class CrossSkewOptions
    {
        [Category("1. Eje y superficie"), DisplayName("Fichero de eje (.EJE)"), Description("Eje de el programa de referencia. Vacío: se designa una polilínea de eje de IM-Terra en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("1. Eje y superficie"), DisplayName("Superficie (.SUP/.MDE)"), Description("Superficie que se corta. Vacío: la superficie actual del dibujo.")]
        [Editor(typeof(SurfaceFileEditor), typeof(UITypeEditor))]
        public string SurfaceFile { get; set; } = "";

        [Category("2. Pks a generar"), DisplayName("Grupos (PK inicial, final, intervalo, esviaje)"), Description("Tabla «Pks a Generar»: cada grupo da un corte en el PK inicial, otro cada intervalo y uno en el PK final, todos con el mismo esviaje (grados centesimales, −100 a 100; 0 = normal al eje). Se edita con «…».")]
        [Editor(typeof(SkewGroupsEditor), typeof(UITypeEditor))]
        public string Groups { get; set; } = "";

        [Category("2. Pks a generar"), DisplayName("Fichero de Pks (.TED)"), Description("Si se indica, sus grupos sustituyen a la tabla (el fichero «Leer…/Grabar…» de el programa de referencia).")]
        [Editor(typeof(TedOpenEditor), typeof(UITypeEditor))]
        public string GroupsFile { get; set; } = "";

        [Category("3. Longitud del perfil"), DisplayName("Longitud a la izquierda (m)"), Description("Anchura del corte a la izquierda del eje, medida sobre la recta esviada.")]
        [Limits(0, 100000)]
        public double Left { get; set; } = 30;

        [Category("3. Longitud del perfil"), DisplayName("Longitud a la derecha (m)"), Description("Anchura del corte a la derecha del eje, medida sobre la recta esviada.")]
        [Limits(0, 100000)]
        public double Right { get; set; } = 30;

        [Category("3. Longitud del perfil"), DisplayName("Extremos"), Description("Qué hacer donde el corte sale de la superficie antes de alcanzar la longitud: cortar, repetir la cota o extrapolarla.")]
        public ExtremosTransversal Ends { get; set; } = ExtremosTransversal.Cortar;

        [Category("4. Resultado"), DisplayName("Fichero .TRE"), Description("Fichero de salida. Vacío: junto al eje, con su nombre.")]
        [Editor(typeof(TreSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("4. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si no se marca y el fichero existe, no se escribe; si se marca, se deja una copia .BAK.")]
        public bool Overwrite { get; set; } = false;
    }
}
