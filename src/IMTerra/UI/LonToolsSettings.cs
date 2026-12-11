using System.ComponentModel;
using System.Drawing.Design;

namespace IMTerra.UI
{
    // Opciones de las órdenes de longitudinales de la spec 064a (Editar, Mezclar, Mezclar con Transversales, Comparación, Convertir de Transversales,
    // un PK de Transversales, Regresión y Convertir Perfil de Dibujo). Se guardan en config.xml dentro de AppSettings.Longitudinales y se muestran con
    // vista previa (Previews.For → LonToolsPreview).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum OperacionLon
    {
        [Description("Desplazar P.K.: cambia el PK inicial y suma la diferencia a todas las distancias")] DesplazarPk,
        [Description("Desplazar Cotas: suma un valor a todas las cotas")] DesplazarCotas,
        [Description("Invertir Perfil: recorre el perfil al revés")] Invertir
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum CodigoRegresion
    {
        [Description("Código del punto")] CodigoDelPunto,
        [Description("Número del punto")] NumeroDelPunto
    }

    /// <summary>Editar ▸ Desplazar P.K., Desplazar Cotas e Invertir Perfil (ITPEREDITAR).</summary>
    public class LonEditOptions
    {
        [Category("1. Ficheros"), DisplayName("Longitudinal (.LON)"), Description("Perfil que se edita.")]
        [Editor(typeof(LonOpenEditor), typeof(UITypeEditor))]
        public string SourceFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Longitudinal de salida"), Description("Vacío: se reescribe el mismo fichero dejando una copia .BAK, como el programa de referencia.")]
        [Editor(typeof(LonSaveEditor), typeof(UITypeEditor))]
        public string TargetFile { get; set; } = "";

        [Category("2. Operación"), DisplayName("Operación"), Description("Qué se hace con el perfil.")]
        public OperacionLon Operation { get; set; } = OperacionLon.DesplazarPk;

        [Category("2. Operación"), DisplayName("Valor"), Description("Desplazar P.K.: el PK inicial nuevo. Desplazar Cotas: lo que se suma a las cotas. Invertir: no se usa.")]
        [EnabledIf(nameof(UsesValue))]
        public double Value { get; set; } = 0;

        [Browsable(false)]
        public bool UsesValue { get { return Operation != OperacionLon.Invertir; } }
    }

    /// <summary>Utilidades ▸ Mezclar Longitudinales (ITPERMEZCLAR).</summary>
    public class LonMergeOptions
    {
        [Category("1. Ficheros"), DisplayName("Primer longitudinal"), Description("Su cabecera pasa al resultado; en un PK repetido, su vértice va primero.")]
        [Editor(typeof(LonOpenEditor), typeof(UITypeEditor))]
        public string File1 { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Segundo longitudinal"), Description("Sus vértices se añaden a los del primero, ordenados por PK.")]
        [Editor(typeof(LonOpenEditor), typeof(UITypeEditor))]
        public string File2 { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Salida"), Description("Fichero .LON que se crea; si existe, se pide confirmación.")]
        [Editor(typeof(LonSaveEditor), typeof(UITypeEditor))]
        public string Output { get; set; } = "";
    }

    /// <summary>Utilidades ▸ Mezclar con Transversales (ITPERMEZCLATRA).</summary>
    public class LonMergeTraOptions
    {
        [Category("1. Ficheros"), DisplayName("Longitudinal (.LON)"), Description("Perfil que se completa.")]
        [Editor(typeof(LonOpenEditor), typeof(UITypeEditor))]
        public string LonFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Transversales (.TRA)"), Description("En cada PK se toma la cota y el código del vértice del eje.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string TraFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Longitudinal de salida"), Description("Vacío: se reescribe el longitudinal dejando una copia .BAK, como el programa de referencia.")]
        [Editor(typeof(LonSaveEditor), typeof(UITypeEditor))]
        public string TargetFile { get; set; } = "";
    }

    /// <summary>Utilidades ▸ Comparación de Perfiles (ITPERCOMPARAR): cuadro «Comparación de Longitudinales» (vértices e intervalo 10, como el programa de referencia).</summary>
    public class LonCompareCadOptions
    {
        [Category("1. Perfiles"), DisplayName("Perfil 1 (.LON)"), Description("Primer longitudinal.")]
        [Editor(typeof(LonOpenEditor), typeof(UITypeEditor))]
        public string File1 { get; set; } = "";

        [Category("1. Perfiles"), DisplayName("Perfil 2 (.LON)"), Description("Segundo longitudinal; la diferencia es 1 − 2.")]
        [Editor(typeof(LonOpenEditor), typeof(UITypeEditor))]
        public string File2 { get; set; } = "";

        [Category("2. P.K."), DisplayName("Inicial"), Description("Si inicial y final son 0, todo el perfil 1.")]
        public double Start { get; set; } = 0;

        [Category("2. P.K."), DisplayName("Final"), Description("Si inicial y final son 0, todo el perfil 1.")]
        public double End { get; set; } = 0;

        [Category("3. Cortes"), DisplayName("Vértices de perfiles"), Description("Cortes en los vértices de los dos perfiles.")]
        public bool Vertices { get; set; } = true;

        [Category("3. Cortes"), DisplayName("Intervalo"), Description("Cortes en los múltiplos del intervalo desde el PK inicial.")]
        public bool UseInterval { get; set; } = true;

        [Category("3. Cortes"), DisplayName("Intervalo (m)"), Description("Distancia entre cortes.")]
        [Limits(0.001, 100000), EnabledIf(nameof(UseInterval))]
        public double Interval { get; set; } = 10;

        [Category("3. Cortes"), DisplayName("Distancias"), Description("PK concretos separados por espacios o «;».")]
        public string Distances { get; set; } = "";
    }

    /// <summary>Crear Perfil ▸ Convertir de Transversales (ITPERDETRA): cuadro «Extraer de Transversales».</summary>
    public class LonFromTraOptions
    {
        [Category("1. Ficheros"), DisplayName("Transversales (.TRA)"), Description("Un vértice por perfil.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string TraFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Longitudinal de salida"), Description("Fichero .LON que se crea; si existe, se pide confirmación.")]
        [Editor(typeof(LonSaveEditor), typeof(UITypeEditor))]
        public string Output { get; set; } = "";

        [Category("2. Perfil"), DisplayName("Distancia a eje (m)"), Description("0: la cota del eje. Otro valor (negativo a la izquierda): la cota interpolada en cada corte a esa distancia.")]
        public double Offset { get; set; } = 0;
    }

    /// <summary>Crear Perfil ▸ Convertir un PK de Transversales (ITPERPKTRA).</summary>
    public class LonPkTraOptions
    {
        [Category("1. Ficheros"), DisplayName("Transversales (.TRA)"), Description("Fichero del que se toma el corte.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string TraFile { get; set; } = "";

        [Category("1. Ficheros"), DisplayName("Longitudinal de salida"), Description("Fichero .LON que se crea; si existe, se pide confirmación.")]
        [Editor(typeof(LonSaveEditor), typeof(UITypeEditor))]
        public string Output { get; set; } = "";

        [Category("2. Perfil"), DisplayName("P.K."), Description("PK del corte; si no está en el fichero, el aviso dice los que hay.")]
        public double Pk { get; set; } = 0;
    }

    /// <summary>Obtener Perfil por Regresión (ITPERREGRESION): cuadro «Perfil por Regresion» con los valores por defecto de el programa de referencia.</summary>
    public class LonRegressionCadOptions
    {
        [Category("1. Eje y puntos"), DisplayName("Eje (.EJE)"), Description("Vacío: se designa el eje en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("1. Eje y puntos"), DisplayName("Puntos"), Description("Todos los del dibujo, designados o de un fichero.")]
        public OrigenPuntos Source { get; set; } = OrigenPuntos.Dibujo;

        [Category("1. Eje y puntos"), DisplayName("Fichero de puntos"), Description("Con «Puntos» en «Un fichero de puntos».")]
        [Editor(typeof(PointFileOpenEditor), typeof(UITypeEditor)), EnabledIf(nameof(FromFile))]
        public string PointsFile { get; set; } = "";

        [Browsable(false)]
        public bool FromFile { get { return Source == OrigenPuntos.Fichero; } }

        [Category("2. PK"), DisplayName("Inicial"), Description("Si inicial y final son 0, todo el eje.")]
        public double Start { get; set; } = 0;

        [Category("2. PK"), DisplayName("Final"), Description("Si inicial y final son 0, todo el eje.")]
        public double End { get; set; } = 0;

        [Category("2. PK"), DisplayName("PK adicionales"), Description("PK separados por espacios o «;»; su cota se interpola entre los vértices vecinos (código «Distancia Especificada»).")]
        public string Extra { get; set; } = "";

        [Category("3. Perfil"), DisplayName("Franja de regresión (m)"), Description("Distancia máxima al eje, a cada lado, de los puntos que se usan.")]
        [Limits(0.001, 100000)]
        public double Band { get; set; } = 5;

        [Category("3. Perfil"), DisplayName("Interpolar extremos"), Description("Añade el PK inicial y el final, extrapolados con los dos vértices vecinos.")]
        public bool Extremes { get; set; } = true;

        [Category("3. Perfil"), DisplayName("Interpolar vértices con cota nula"), Description("Sí: la cota 0 se interpola entre los vecinos. No: el vértice se quita (como dice el manual de el programa de referencia).")]
        public bool InterpolateZero { get; set; } = true;

        [Category("4. Código"), DisplayName("Código del vértice"), Description("Qué se escribe como código de cada vértice del .LON.")]
        public CodigoRegresion Code { get; set; } = CodigoRegresion.CodigoDelPunto;
    }

    /// <summary>Crear Perfil ▸ Convertir Perfil de Dibujo (ITPERDEDIBUJO): «Parámetros del Longitudinal» (polilínea suelta) e intervalo de PK.</summary>
    public class LonFromDrawingOptions
    {
        [Category("1. Polilínea suelta"), DisplayName("PK inicial"), Description("PK del primer vértice de la polilínea. Un perfil de IM-Terra usa su propio marco.")]
        public double Pk0 { get; set; } = 0;

        [Category("1. Polilínea suelta"), DisplayName("Cota inicial"), Description("Cota del primer vértice de la polilínea.")]
        public double Z0 { get; set; } = 0;

        [Category("1. Polilínea suelta"), DisplayName("Escala horizontal"), Description("1:H; PK = PK inicial + Δx·H/1000 (el programa de referencia: 1000).")]
        [Limits(1, 1000000)]
        public double ScaleH { get; set; } = 1000;

        [Category("1. Polilínea suelta"), DisplayName("Escala vertical"), Description("1:V; cota = cota inicial + Δy·V/1000 (el programa de referencia: 100).")]
        [Limits(1, 1000000)]
        public double ScaleV { get; set; } = 100;

        [Category("2. Intervalo"), DisplayName("P.K. inicial"), Description("Si inicial y final son 0, todo el perfil. Solo se guardan los vértices dentro del intervalo.")]
        public double Start { get; set; } = 0;

        [Category("2. Intervalo"), DisplayName("P.K. final"), Description("Si inicial y final son 0, todo el perfil.")]
        public double End { get; set; } = 0;
    }

    /// <summary>Sección «Longitudinales» de config.xml (spec 064a).</summary>
    public class LonToolsSettings
    {
        public LonEditOptions Edit { get; set; } = new LonEditOptions();
        public LonMergeOptions Merge { get; set; } = new LonMergeOptions();
        public LonMergeTraOptions MergeTra { get; set; } = new LonMergeTraOptions();
        public LonCompareCadOptions Compare { get; set; } = new LonCompareCadOptions();
        public LonFromTraOptions FromTra { get; set; } = new LonFromTraOptions();
        public LonPkTraOptions PkTra { get; set; } = new LonPkTraOptions();
        public LonRegressionCadOptions Regression { get; set; } = new LonRegressionCadOptions();
        public LonFromDrawingOptions FromDrawing { get; set; } = new LonFromDrawingOptions();
        // Perfil dibujado (spec 064b)
        public LonIncorporaOptions Incorpora { get; set; } = new LonIncorporaOptions();
        public LonProjectPointsOptions ProjectPoints { get; set; } = new LonProjectPointsOptions();
        public LonProjectPolylineOptions ProjectPolyline { get; set; } = new LonProjectPolylineOptions();
        public LonPlanPointsOptions PlanPoints { get; set; } = new LonPlanPointsOptions();
        public LonToPlanOptions ToPlan { get; set; } = new LonToPlanOptions();
        public LonLabelOptions Label { get; set; } = new LonLabelOptions();
        public LonBlockOptions Block { get; set; } = new LonBlockOptions();
        public LonTextOptions Text { get; set; } = new LonTextOptions();
        // Líneas Eléctricas (spec 064c)
        public LonCatenaryOptions Catenary { get; set; } = new LonCatenaryOptions();
        // Hojas de Cartografía y Sección en Perfil (spec 064d)
        public LonSheetsOptions Sheets { get; set; } = new LonSheetsOptions();
        public LonSectionOptions Section { get; set; } = new LonSectionOptions();
    }
}
