using System;
using System.ComponentModel;
using System.Drawing.Design;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Mediciones de áreas (spec 038): opciones de ITAREAS, ITMEDPLATAFORMA, ITMEDTRANSVERSALES e ITMEDTALUDES. Cada comando tiene su clase de opciones, que se muestra
    // en un diálogo con vista previa (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Areas (sección opcional).

    public enum PlantaAlzado
    {
        [Description("Superficie en planta: anchura horizontal")] Planta,
        [Description("Superficie desarrollada: a lo largo de cada vector")] Alzado
    }

    public enum TipoMedicion
    {
        [Description("Superficies en planta (proyección horizontal)")] SuperficiesPlanta,
        [Description("Superficies desarrolladas (a lo largo de la sección)")] SuperficiesDesarrolladas,
        [Description("Longitudes de los elementos del perfil")] Longitudes
    }

    public enum CapaMedicion
    {
        [Description("Rasante: la cabeza del firme")] Rasante,
        [Description("Subrasante: la base del firme")] Subrasante
    }

    /// <summary>Datos comunes: segmento, intervalo de P.K. y fichero de salida.</summary>
    public class AreasBaseOptions
    {
        [Category("1. Segmento"), DisplayName("Fichero .ITSEG"), Description("Segmento con eje, rasante y sección tipo (.ITSEC); el peralte y el sobreancho se toman de sus .PER y .SOB. Menos Plataforma, necesitan también las transversales del terreno (.TRA).")]
        [Editor(typeof(ItsegOpenEditor), typeof(UITypeEditor))]
        public string SegmentFile { get; set; } = "";

        [Category("2. P.K."), DisplayName("P.K. inicial"), Description("Primer P.K. del listado (m). Menor que el del eje: se toma el del eje.")]
        public double PkStart { get; set; } = 0;

        [Category("2. P.K."), DisplayName("P.K. final"), Description("Último P.K. (m). 0: el final del eje. El último P.K. no tiene fila de tramo.")]
        public double PkEnd { get; set; } = 0;

        [Category("2. P.K."), DisplayName("Intervalo (m)"), Description("Distancia entre P.K. del listado. 0: solo los puntos singulares.")]
        [Limits(0, 100000)]
        public double Interval { get; set; } = 5;

        [Category("2. P.K."), DisplayName("Puntos singulares"), Description("Añade los P.K. donde cambia el eje (cada elemento) y las filas del peralte y del sobreancho.")]
        public bool Singular { get; set; } = true;

        [Category("4. Resultado"), DisplayName("Fichero de salida"), Description("Texto (.txt, con el formato del listado de el programa de referencia) o CSV (.csv). Vacío: solo el resumen en la línea de comandos y el listado en ventana o tabla.")]
        [Editor(typeof(FirmListingSaveEditor), typeof(UITypeEditor))]
        public string OutputFile { get; set; } = "";
    }

    /// <summary>Listado de Áreas (ITAREAS): tierra vegetal, terraplén, desmonte por tipo de terreno, ocupación y asiento de terraplén.</summary>
    public class AreasCadOptions : AreasBaseOptions
    {
        [Category("3. Cálculo"), DisplayName("Factor de desmonte"), Description("Multiplica las áreas de desmonte (esponjamiento). El listado de Ejemplo10 de el programa de referencia cuadra con 1,1.")]
        [Limits(0, 1000)]
        public double CutFactor { get; set; } = 1;

        [Category("3. Cálculo"), DisplayName("Factor de terraplén"), Description("Multiplica las áreas de terraplén (compactación). El listado de Ejemplo10 de el programa de referencia cuadra con 0,9.")]
        [Limits(0, 1000)]
        public double FillFactor { get; set; } = 1;

        [Category("3. Cálculo"), DisplayName("Superficie mínima (m²)"), Description("Cada tramo elemental de menos de esta superficie vale 0, como en el programa de referencia (0,2).")]
        [Limits(0, 100000)]
        public double MinArea { get; set; } = 0.2;
    }

    /// <summary>Mediciones de Plataforma (ITMEDPLATAFORMA): anchura de cada vector de la plataforma por tramo.</summary>
    public class PlatformCadOptions : AreasBaseOptions
    {
        [Category("3. Cálculo"), DisplayName("Tipo de cálculo"), Description("Planta (anchura horizontal) o alzado (desarrollada a lo largo del vector).")]
        public PlantaAlzado Calc { get; set; } = PlantaAlzado.Planta;

        [Category("3. Cálculo"), DisplayName("Vectores a listar"), Description("Nombres de los vectores separados por «;» (p. ej. «Carril izq. 1; Carril der. 1»). Vacío: todos los de la sección.")]
        public string Vectors { get; set; } = "";
    }

    /// <summary>Mediciones de Transversales (ITMEDTRANSVERSALES): coronación, taludes, muros y cunetas.</summary>
    public class TransversalsCadOptions : AreasBaseOptions
    {
        [Category("3. Cálculo"), DisplayName("Tipo de cálculo"), Description("Superficies en planta o desarrolladas, o longitudes de los elementos del perfil.")]
        public TipoMedicion Calc { get; set; } = TipoMedicion.SuperficiesPlanta;

        [Category("3. Cálculo"), DisplayName("Capa de firme"), Description("Línea de la sección que se mide: la rasante (cabeza del firme) o la subrasante. Con la rasante se reproduce el programa de referencia.")]
        public CapaMedicion Layer { get; set; } = CapaMedicion.Rasante;
    }

    /// <summary>Mediciones de Taludes (ITMEDTALUDES): taludes de desmonte y terraplén por lado; el desmonte por tipo de terreno.</summary>
    public class SlopesCadOptions : AreasBaseOptions
    {
        [Category("3. Cálculo"), DisplayName("Tipo de cálculo"), Description("Superficies en planta o desarrolladas, o longitudes de los taludes.")]
        public TipoMedicion Calc { get; set; } = TipoMedicion.SuperficiesPlanta;
    }

    /// <summary>Opciones de los comandos de mediciones de áreas (sección opcional «Areas» de config.xml).</summary>
    public class AreasSettings
    {
        public AreasCadOptions Areas { get; set; } = new AreasCadOptions();
        public PlatformCadOptions Platform { get; set; } = new PlatformCadOptions();
        public TransversalsCadOptions Transversals { get; set; } = new TransversalsCadOptions();
        public SlopesCadOptions Slopes { get; set; } = new SlopesCadOptions();
    }
}
