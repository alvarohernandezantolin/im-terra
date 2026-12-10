using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms;

namespace IMTerra.UI
{
    // Opciones de las órdenes de rasante de la spec 063 (Analizar Puntos, Comparar, Copiar Rasante a Terreno, Adaptar a Longitudinal y Rasante
    // Automática). Se guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Grade y se muestran con vista previa (Previews.For).

    /// <summary>Selector de un fichero .LON de salida.</summary>
    public class LonSaveEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            using (var dlg = new SaveFileDialog { Filter = "Perfil longitudinal de REF (*.lon)|*.lon", Title = "Fichero de Perfil Longitudinal", DefaultExt = "lon", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : value;
        }
    }

    /// <summary>Analizar Puntos en Perfil (ITRASANALIZAR): lo que se recuerda del cuadro.</summary>
    public class GradeAnalyzeOptions
    {
        [Category("1. PK"), DisplayName("Intervalo"), Description("Añade los múltiplos del intervalo desde el PK inicial (el final no se fuerza, como el programa de referencia).")]
        public bool UseInterval { get; set; } = true;

        [Category("1. PK"), DisplayName("Intervalo (m)"), Description("Distancia entre los PK del intervalo.")]
        [Limits(0.001, 100000)]
        public double Interval { get; set; } = 20;
    }

    /// <summary>Comparar Rasantes (ITRASCOMPARAR): cuadro «Comparación de Rasantes» (por defecto, vértices e intervalo 10, como el programa de referencia).</summary>
    public class GradeCompareCadOptions
    {
        [Category("1. Rasantes"), DisplayName("Rasante 1 (.RAS)"), Description("Vacío: se designa la rasante en el dibujo.")]
        [Editor(typeof(RasOpenEditor), typeof(UITypeEditor))]
        public string File1 { get; set; } = "";

        [Category("1. Rasantes"), DisplayName("Rasante 2 (.RAS)"), Description("Vacío: se designa la rasante en el dibujo.")]
        [Editor(typeof(RasOpenEditor), typeof(UITypeEditor))]
        public string File2 { get; set; } = "";

        [Category("2. P.K."), DisplayName("Inicial"), Description("PK inicial; si inicial y final son 0, todo el tramo de la rasante 1.")]
        public double Start { get; set; } = 0;

        [Category("2. P.K."), DisplayName("Final"), Description("PK final; si inicial y final son 0, todo el tramo de la rasante 1.")]
        public double End { get; set; } = 0;

        [Category("3. Cortes"), DisplayName("Vértices de rasante"), Description("Cortes en los vértices de las dos rasantes.")]
        public bool Vertices { get; set; } = true;

        [Category("3. Cortes"), DisplayName("Intervalo"), Description("Cortes en los múltiplos del intervalo desde el PK inicial.")]
        public bool UseInterval { get; set; } = true;

        [Category("3. Cortes"), DisplayName("Intervalo (m)"), Description("Distancia entre cortes.")]
        [Limits(0.001, 100000)]
        public double Interval { get; set; } = 10;

        [Category("3. Cortes"), DisplayName("Distancias"), Description("PK concretos separados por espacios o «;».")]
        public string Distances { get; set; } = "";
    }

    /// <summary>Copiar Rasante a Terreno (ITRASALON).</summary>
    public class GradeToLonOptions
    {
        [Category("1. Fichero"), DisplayName("Perfil longitudinal (.LON)"), Description("Fichero que se crea.")]
        [Editor(typeof(LonSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";

        [Category("1. Fichero"), DisplayName("Sobrescribir"), Description("Sustituir el fichero si ya existe.")]
        public bool Overwrite { get; set; } = false;

        [Category("2. Intervalo"), DisplayName("P.K. Inicial"), Description("Si inicial y final son 0, toda la rasante.")]
        public double Start { get; set; } = 0;

        [Category("2. Intervalo"), DisplayName("P.K. Final"), Description("Si inicial y final son 0, toda la rasante.")]
        public double End { get; set; } = 0;

        [Category("2. Intervalo"), DisplayName("Intervalo acuerdos verticales (m)"), Description("Un punto cada tantos metros en todo el tramo (como el programa de referencia, también en las rectas), más vértices y tangencias.")]
        [Limits(0.001, 100000)]
        public double Interval { get; set; } = 1;
    }

    /// <summary>Adaptar a Longitudinal (ITRASADAPTAR).</summary>
    public class GradeAdaptOptions
    {
        [Category("1. Tramo"), DisplayName("Designar los PK en el perfil"), Description("Sí: se designan los dos PK sobre el perfil, como el programa de referencia. No: se usan los de abajo.")]
        public bool Designate { get; set; } = true;

        [Category("1. Tramo"), DisplayName("P.K. Inicial"), Description("Con «Designar» en No.")]
        public double Pk1 { get; set; } = 0;

        [Category("1. Tramo"), DisplayName("P.K. Final"), Description("Con «Designar» en No.")]
        public double Pk2 { get; set; } = 100;

        [Category("2. Fichero"), DisplayName("Guardar también en .RAS"), Description("Vacío: solo se redibuja la rasante. el programa de referencia reescribe el .RAS del segmento sin preguntar; aquí solo si se indica.")]
        [Editor(typeof(RasSaveEditor), typeof(UITypeEditor))]
        public string File { get; set; } = "";
    }

    /// <summary>Rasante Automática (ITRASAUTO): cuadro de el programa de referencia; los extremos se proponen con el terreno del perfil.</summary>
    public class GradeAutoOptions
    {
        [Category("1. Extremos"), DisplayName("PK Inicial"), Description("Se propone el inicio del perfil.")]
        public double PkStart { get; set; } = 0;

        [Category("1. Extremos"), DisplayName("PK Final"), Description("Se propone el final del perfil.")]
        public double PkEnd { get; set; } = 0;

        [Category("1. Extremos"), DisplayName("Cota Inicial"), Description("Se propone la del terreno.")]
        public double ElevationStart { get; set; } = 0;

        [Category("1. Extremos"), DisplayName("Cota Final"), Description("Se propone la del terreno.")]
        public double ElevationEnd { get; set; } = 0;

        [Category("2. Condiciones"), DisplayName("Diferencia Máxima (m)"), Description("Diferencia de cota entre terreno y rasante que se busca.")]
        [Limits(0, 10000)]
        public double MaxDifference { get; set; } = 1;

        [Category("2. Condiciones"), DisplayName("Pendiente Máxima (%)"), Description("No puede ser menor que la pendiente total entre los extremos.")]
        [Limits(0.01, 100)]
        public double MaxSlope { get; set; } = 5;

        [Category("2. Condiciones"), DisplayName("Tangente Mínima (m)"), Description("Longitud mínima de acuerdo (2T), como la «tangente» de el programa de referencia.")]
        [Limits(0, 100000)]
        public double MinTangent { get; set; } = 25;

        [Category("3. Dibujo"), DisplayName("Nombre"), Description("Nombre de la rasante.")]
        public string Name { get; set; } = "Automática";

        [Category("3. Dibujo"), DisplayName("Capa de la rasante"), Description("Capa de la polilínea de la rasante.")]
        public string Layer { get; set; } = "PERLONG-RASANTE";

        [Category("3. Dibujo"), DisplayName("Añadir filas a la guitarra"), Description("Añade COTA RASANTE, COTA ROJA y PENDIENTE bajo la guitarra del perfil.")]
        public bool Guitar { get; set; } = true;
    }
}
