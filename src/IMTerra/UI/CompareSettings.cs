using System;
using System.ComponentModel;
using System.Drawing.Design;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Comparar superficies en perfiles (spec 042): opciones de ITCOMPARAR. Se muestran en un diálogo con vista previa (Previews.For) y se guardan en
    // %APPDATA%\IMTerra\config.xml dentro de AppSettings.Comparar (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum LineaCorte
    {
        [Description("Un eje (.EJE o .ITSEG) o la polilínea que se designe en el dibujo")] Eje,
        [Description("Perfil rápido: dos puntos en el dibujo, sin eje")] DosPuntos
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum QueComparar
    {
        [Description("La matriz de perfiles transversales con las superficies superpuestas")] Transversales,
        [Description("El perfil longitudinal de la línea con las superficies superpuestas")] Longitudinal,
        [Description("Los transversales y, debajo, el longitudinal")] Ambos
    }

    /// <summary>Comparar las superficies del trabajo en perfiles transversales y longitudinal (ITCOMPARAR).</summary>
    public class CompareCadOptions
    {
        [Category("1. Línea"), DisplayName("Línea de corte"), Description("Un eje o una polilínea (PK desde 0) o dos puntos para un perfil rápido. Las superficies son las visibles de ITSUPCONJUNTO.")]
        public LineaCorte Line { get; set; } = LineaCorte.Eje;

        [Category("1. Línea"), DisplayName("Fichero de eje"), Description("Eje (.EJE) o segmento (.ITSEG). Vacío: se pide designar la polilínea en el dibujo.")]
        [Editor(typeof(EjeOpenEditor), typeof(UITypeEditor))]
        public string AxisFile { get; set; } = "";

        [Category("1. Línea"), DisplayName("Superficie de referencia"), Description("Nombre de la superficie contra la que se rellenan y se cubican las demás. Vacío: la primera visible del conjunto.")]
        public string Reference { get; set; } = "";

        [Category("2. Muestreo"), DisplayName("P.K. inicial"), Description("P.K. del primer perfil (m). 0 o menos: el inicio de la línea.")]
        public double PkStart { get; set; } = 0;

        [Category("2. Muestreo"), DisplayName("P.K. final"), Description("P.K. del último perfil (m). 0: el final de la línea.")]
        public double PkEnd { get; set; } = 0;

        [Category("2. Muestreo"), DisplayName("Intervalo (m)"), Description("Separación entre perfiles en recta.")]
        [Limits(0.01, 100000)]
        public double Interval { get; set; } = 5;

        [Category("2. Muestreo"), DisplayName("Intervalo en curva (m)"), Description("Separación dentro de las curvas y clotoides.")]
        [Limits(0.01, 100000)]
        public double CurveInterval { get; set; } = 5;

        [Category("2. Muestreo"), DisplayName("Puntos singulares"), Description("Añade los límites de cada elemento del eje.")]
        public bool Singular { get; set; } = true;

        [Category("2. Muestreo"), DisplayName("Ancho a la izquierda (m)"), Description("Distancia de cada perfil al eje a la izquierda.")]
        [Limits(0.1, 10000)]
        public double Left { get; set; } = 50;

        [Category("2. Muestreo"), DisplayName("Ancho a la derecha (m)"), Description("Distancia de cada perfil al eje a la derecha.")]
        [Limits(0.1, 10000)]
        public double Right { get; set; } = 50;

        [Category("2. Muestreo"), DisplayName("Solo P.K. comunes"), Description("Solo se dibujan los perfiles que tienen todas las superficies (como «Solo PKs comunes» de el programa de referencia); si no, también los parciales.")]
        public bool CommonOnly { get; set; } = true;

        [Category("3. Dibujo"), DisplayName("Qué dibujar"), Description("Transversales, perfil longitudinal o ambos con el mismo cuadro.")]
        public QueComparar Draw { get; set; } = QueComparar.Transversales;

        [Category("3. Dibujo"), DisplayName("Exageración del longitudinal"), Description("Veces que se exageran las alturas del perfil longitudinal respecto a las distancias.")]
        [Limits(0.1, 1000)]
        public double LongExaggeration { get; set; } = 10;

        [Category("3. Dibujo"), DisplayName("Título"), Description("Título de la matriz de perfiles (también el del vínculo con los .TRA).")]
        public string Title { get; set; } = "Comparación de superficies";

        [Category("3. Dibujo"), DisplayName("Filas"), Description("Filas de la matriz de perfiles. 0: propuesta automática.")]
        [Limits(0, 1000)]
        public int Rows { get; set; } = 0;

        [Category("3. Dibujo"), DisplayName("Columnas"), Description("Columnas de la matriz de perfiles. 0: propuesta automática.")]
        [Limits(0, 1000)]
        public int Columns { get; set; } = 0;

        [Category("3. Dibujo"), DisplayName("Escala horizontal"), Description("Denominador de la escala horizontal (1000 = 1:1000).")]
        [Limits(1, 100000)]
        public double HScale { get; set; } = 1000;

        [Category("3. Dibujo"), DisplayName("Escala vertical"), Description("Denominador de la escala vertical; menor que la horizontal exagera las alturas.")]
        [Limits(1, 100000)]
        public double VScale { get; set; } = 1000;

        [Category("3. Dibujo"), DisplayName("Altura del texto"), Description("Altura de los textos del dibujo.")]
        [Limits(0.1, 100)]
        public double TextHeight { get; set; } = 1.5;

        [Category("3. Dibujo"), DisplayName("Guitarra"), Description("Distancias, cotas y códigos de la superficie de referencia bajo cada perfil.")]
        public bool Guitar { get; set; } = true;

        [Category("3. Dibujo"), DisplayName("Rellenar desmonte y terraplén"), Description("Sombrea entre cada superficie y la de referencia: rojo lo que queda por debajo (desmonte) y verde lo que queda por encima (terraplén).")]
        public bool Fill { get; set; } = true;

        [Category("3. Dibujo"), DisplayName("Leyenda"), Description("Nombre y color de cada superficie y de los rellenos, arriba a la izquierda.")]
        public bool Legend { get; set; } = true;

        [Category("4. Volúmenes"), DisplayName("Método"), Description("Áreas medias o prismatoide, como la cubicación por perfiles (ITTRAVOLUMEN).")]
        public MetodoCubPerfiles Method { get; set; } = MetodoCubPerfiles.AreasMedias;

        [Category("4. Volúmenes"), DisplayName("Factor de desmonte"), Description("Multiplica el desmonte (esponjamiento).")]
        [Limits(0, 1000)]
        public double CutFactor { get; set; } = 1;

        [Category("4. Volúmenes"), DisplayName("Factor de terraplén"), Description("Multiplica el terraplén (compactación).")]
        [Limits(0, 1000)]
        public double FillFactor { get; set; } = 1;

        [Category("4. Volúmenes"), DisplayName("Superficie mínima (m²)"), Description("Cada tramo elemental de menos de esta superficie vale 0, como en el programa de referencia.")]
        [Limits(0, 100000)]
        public double MinArea { get; set; } = 0.2;

        [Category("5. Ficheros"), DisplayName("Escribir .TRA de cada superficie"), Description("Escribe un .TRA por superficie con el nombre <superficie>_<eje>.TRA, como el programa de referencia (marcado por defecto). Si dos dan el mismo nombre se avisa y la segunda lleva un sufijo.")]
        public bool WriteFiles { get; set; } = true;

        [Category("5. Ficheros"), DisplayName("Carpeta de los ficheros"), Description("Dónde se escriben los .TRA. Vacío: la carpeta del eje o, en un perfil rápido, la del dibujo.")]
        public string OutputFolder { get; set; } = "";

        [Category("5. Ficheros"), DisplayName("CSV de áreas y volúmenes"), Description("Escribe la tabla de áreas y volúmenes por P.K. y los totales en este fichero. Vacío: solo se muestra el listado.")]
        [Editor(typeof(TextSaveEditor), typeof(UITypeEditor))]
        public string CsvFile { get; set; } = "";
    }

    /// <summary>Opciones del comando de comparación (sección opcional «Comparar» de config.xml).</summary>
    public class CompareSettings
    {
        public CompareCadOptions Compare { get; set; } = new CompareCadOptions();
    }
}
