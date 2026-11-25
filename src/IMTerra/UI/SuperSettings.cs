using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Opciones de peraltes y sobreanchos (spec 028). Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa (Previews.For)
    // y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Peraltes (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OperacionPeralte
    {
        [Description("Listar los vértices o un intervalo de PK")] Listar,
        [Description("Insertar un vértice en un PK")] Insertar,
        [Description("Borrar el vértice de un PK")] Borrar,
        [Description("Modificar los valores del vértice de un PK")] Modificar,
        [Description("Desplazar todos los PK (nuevo PK inicial)")] Desplazar
    }

    /// <summary>Selector de una tabla de peraltes .dat existente.</summary>
    public class DatOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Tabla de peraltes (*.dat)|*.dat|Todos los ficheros|*.*", Title = "Tabla de peraltes" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de una tabla de sobreanchos .tsb existente.</summary>
    public class TsbOpenEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new OpenFileDialog { Filter = "Tabla de sobreanchos (*.tsb)|*.tsb|Todos los ficheros|*.*", Title = "Tabla de sobreanchos" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .PER de salida.</summary>
    public class PerSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Peralte de REF (*.per)|*.per", Title = "Guardar el peralte", DefaultExt = "per", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Selector de un fichero .SOB de salida.</summary>
    public class SobSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Sobreancho de REF (*.sob)|*.sob", Title = "Guardar el sobreancho", DefaultExt = "sob", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Generar el .PER de un eje (ITPERALGEN).</summary>
    public class PeralGenOptions
    {
        [Category("1. Norma"), DisplayName("Velocidad de proyecto (km/h)"), Description("Velocidad de la tabla de peraltes que se aplica; debe estar en la tabla.")]
        [Limits(10, 200)]
        public double Speed { get; set; } = 80;

        [Category("1. Norma"), DisplayName("Bombeo (%)"), Description("Pendiente del bombeo en rectas (siempre se interpreta negativo, como en el programa de referencia). Si la tabla trae el parámetro @PeralteBombeo se usa el de la tabla.")]
        [Limits(0.1, 10)]
        public double Bombeo { get; set; } = 2;

        [Category("1. Norma"), DisplayName("Tabla de peraltes (.dat)"), Description("Tabla de el programa de referencia (carpeta Config\\<país>\\peraltes): filas «velocidad radio peralte» y parámetros @… . Si se deja vacío se usa la tabla propia.")]
        [Editor(typeof(DatOpenEditor), typeof(UITypeEditor))]
        public string TableFile { get; set; } = "";

        [Category("1. Norma"), DisplayName("Tabla propia"), Description("Filas «velocidad radio peralte» separadas por «;», por ejemplo «80 300 7; 80 1000 4.07». Solo se usa si no hay un .dat.")]
        public string OwnTable { get; set; } = "";

        [Category("2. Resultado"), DisplayName("Fichero .PER"), Description("Fichero de salida.")]
        [Editor(typeof(PerSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("2. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si no se marca y el fichero existe, no se escribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Generar el .SOB de un eje (ITSOBGEN).</summary>
    public class SobGenOptions
    {
        [Category("1. Norma"), DisplayName("Velocidad (km/h)"), Description("Velocidad de la tabla de sobreanchos; debe estar en la tabla.")]
        [Limits(10, 200)]
        public double Speed { get; set; } = 80;

        [Category("1. Norma"), DisplayName("Tabla del vehículo (.tsb)"), Description("Tabla de el programa de referencia del vehículo (carpeta Config\\<país>\\sobreanchos): filas «velocidad radio sobreancho». Si se deja vacío se usa la tabla propia.")]
        [Editor(typeof(TsbOpenEditor), typeof(UITypeEditor))]
        public string TableFile { get; set; } = "";

        [Category("1. Norma"), DisplayName("Tabla propia"), Description("Filas «velocidad radio sobreancho» separadas por «;», por ejemplo «80 25 0.46; 80 80 0.14». Solo se usa si no hay un .tsb.")]
        public string OwnTable { get; set; } = "";

        [Category("2. Resultado"), DisplayName("Fichero .SOB"), Description("Fichero de salida.")]
        [Editor(typeof(SobSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";

        [Category("2. Resultado"), DisplayName("Sobrescribir si existe"), Description("Si no se marca y el fichero existe, no se escribe.")]
        public bool Overwrite { get; set; } = false;
    }

    /// <summary>Listar y editar un .PER (ITPERALLIST).</summary>
    public class PeralEditOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .PER"), Description("Fichero de peraltes que se lista o se edita.")]
        [Editor(typeof(PerOpenEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("2. Operación"), DisplayName("Operación"), Description("Listar, insertar, borrar, modificar o desplazar el PK inicial.")]
        public OperacionPeralte Operation { get; set; } = OperacionPeralte.Listar;

        [Category("2. Operación"), DisplayName("Intervalo (m)"), Description("Al listar: una fila cada tantos metros (con interpolación). 0 = solo los vértices. Con intervalo el listado es de solo lectura.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 0;

        [Category("2. Operación"), DisplayName("PK"), Description("PK del vértice (insertar, borrar y modificar).")]
        public double Pk { get; set; } = 0;

        [Category("2. Operación"), DisplayName("Peralte izquierdo (%)"), Description("Valor a la izquierda (positivo = el lado sube al alejarse del eje).")]
        public double Left { get; set; } = -2;

        [Category("2. Operación"), DisplayName("Peralte derecho (%)"), Description("Valor a la derecha.")]
        public double Right { get; set; } = -2;

        [Category("2. Operación"), DisplayName("Vértice de bombeo (B)"), Description("Marca el vértice con la «B» de el programa de referencia.")]
        public bool Bombeo { get; set; } = false;

        [Category("2. Operación"), DisplayName("Nuevo PK inicial"), Description("Al desplazar: PK del primer vértice.")]
        public double NewStart { get; set; } = 0;

        [Category("3. Resultado"), DisplayName("Guardar como"), Description("Fichero de salida de las ediciones; vacío = el mismo fichero (que se sobrescribe).")]
        [Editor(typeof(PerSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Invertir el sentido del peralte de un .PER (ITPERALINV).</summary>
    public class PeralInvertOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .PER"), Description("Fichero de peraltes que se invierte (intercambia izquierda y derecha manteniendo el bombeo).")]
        [Editor(typeof(PerOpenEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("1. Fichero"), DisplayName("Guardar como"), Description("Fichero de salida; vacío = el mismo fichero (que se sobrescribe).")]
        [Editor(typeof(PerSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Listar y editar un .SOB (ITSOBLIST).</summary>
    public class SobEditOptions
    {
        [Category("1. Fichero"), DisplayName("Fichero .SOB"), Description("Fichero de sobreanchos que se lista o se edita.")]
        [Editor(typeof(SobOpenEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("2. Operación"), DisplayName("Operación"), Description("Listar, insertar, borrar, modificar o desplazar el PK inicial.")]
        public OperacionPeralte Operation { get; set; } = OperacionPeralte.Listar;

        [Category("2. Operación"), DisplayName("Intervalo (m)"), Description("Al listar: una fila cada tantos metros. 0 = solo los vértices.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 0;

        [Category("2. Operación"), DisplayName("PK"), Description("PK del vértice (insertar, borrar y modificar).")]
        public double Pk { get; set; } = 0;

        [Category("2. Operación"), DisplayName("Sobreancho izquierdo (m)"), Description("Sobreancho a la izquierda.")]
        [Limits(0, 20)]
        public double Left { get; set; } = 0;

        [Category("2. Operación"), DisplayName("Sobreancho derecho (m)"), Description("Sobreancho a la derecha.")]
        [Limits(0, 20)]
        public double Right { get; set; } = 0;

        [Category("2. Operación"), DisplayName("Nuevo PK inicial"), Description("Al desplazar: PK del primer vértice.")]
        public double NewStart { get; set; } = 0;

        [Category("3. Resultado"), DisplayName("Guardar como"), Description("Fichero de salida de las ediciones; vacío = el mismo fichero (que se sobrescribe).")]
        [Editor(typeof(SobSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Opciones de los comandos de peraltes y sobreanchos (sección opcional <c>Peraltes</c> de config.xml).</summary>
    public class SuperSettings
    {
        public PeralGenOptions PeralGen { get; set; } = new PeralGenOptions();
        public SobGenOptions SobGen { get; set; } = new SobGenOptions();
        public PeralEditOptions PeralEdit { get; set; } = new PeralEditOptions();
        public PeralInvertOptions PeralInvert { get; set; } = new PeralInvertOptions();
        public SobEditOptions SobEdit { get; set; } = new SobEditOptions();
    }
}
