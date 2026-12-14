using System;
using System.ComponentModel;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Cubicación por segmento (spec 039): opciones de ITSEGCUBICAR e ITSEGVOLUMENES. Cada comando tiene su clase de opciones, que se muestra en un diálogo con vista previa
    // (Previews.For) y se guarda en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Cubicacion (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum MetodoVolumenSegmento
    {
        [Description("Volumen = longitud × media de las dos superficies")] AreasMedias,
        [Description("Volumen = longitud / 3 × (S1 + S2 + raíz de S1·S2)")] Prismatoides
    }

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum TipoListadoCubicacion
    {
        [Description("Una fila por P.K. con las superficies y los volúmenes acumulados")] Normal,
        [Description("Añade entre cada dos P.K. la fila con el volumen del tramo")] Acumulado,
        [Description("Superficies y volúmenes a la izquierda y a la derecha del eje")] PorLados
    }

    /// <summary>Datos comunes de los dos comandos: método, factores, superficie mínima y decimales.</summary>
    public class CubicationBaseOptions : AreasBaseOptions
    {
        [Category("3. Cálculo"), DisplayName("Método"), Description("Áreas medias o prismatoides (como el programa de referencia).")]
        public MetodoVolumenSegmento Method { get; set; } = MetodoVolumenSegmento.AreasMedias;

        [Category("3. Cálculo"), DisplayName("Factor de desmonte"), Description("Multiplica las áreas de desmonte (esponjamiento). 1: sin factor. El cuadro de cubicación de el programa de referencia propone 1,1 en esta instalación.")]
        [Limits(0, 1000)]
        public double CutFactor { get; set; } = 1;

        [Category("3. Cálculo"), DisplayName("Factor de terraplén"), Description("Multiplica las áreas de terraplén (compactación). 1: sin factor. El cuadro de cubicación de el programa de referencia propone 0,9 en esta instalación.")]
        [Limits(0, 1000)]
        public double FillFactor { get; set; } = 1;

        [Category("3. Cálculo"), DisplayName("Superficie mínima (m²)"), Description("Cada tramo elemental de menos de esta superficie vale 0, como en el programa de referencia (0,2).")]
        [Limits(0, 100000)]
        public double MinArea { get; set; } = 0.2;

        [Category("4. Resultado"), DisplayName("Decimales"), Description("Decimales de los listados de texto y CSV.")]
        [Limits(0, 6)]
        public int Decimals { get; set; } = 3;
    }

    /// <summary>Listado de Cubicación de un segmento (ITSEGCUBICAR).</summary>
    public class CubicationCadOptions : CubicationBaseOptions
    {
        [Category("3. Cálculo"), DisplayName("Volumen de partida de desmonte"), Description("Volumen acumulado de desmonte en el primer P.K.; se suma al resultado.")]
        public double InitialCut { get; set; } = 0;

        [Category("3. Cálculo"), DisplayName("Volumen de partida de terraplén"), Description("Volumen acumulado de terraplén en el primer P.K.; se suma al resultado.")]
        public double InitialFill { get; set; } = 0;

        [Category("3. Cálculo"), DisplayName("Volumen de partida de tierra vegetal"), Description("Volumen acumulado de tierra vegetal en el primer P.K.; se suma al resultado.")]
        public double InitialTopsoil { get; set; } = 0;

        [Category("4. Resultado"), DisplayName("Tipo de listado"), Description("Normal, acumulado (con la fila de cada tramo) o por lados (izquierda y derecha del eje).")]
        public TipoListadoCubicacion Layout { get; set; } = TipoListadoCubicacion.Normal;
    }

    /// <summary>Listado de Volúmenes de un segmento (ITSEGVOLUMENES): volumen de cada tramo.</summary>
    public class VolumesCadOptions : CubicationBaseOptions { }

    /// <summary>Opciones de los comandos de cubicación por segmento (sección opcional «Cubicacion» de config.xml).</summary>
    public class CubicationSettings
    {
        public CubicationCadOptions Cubication { get; set; } = new CubicationCadOptions();
        public VolumesCadOptions Volumes { get; set; } = new VolumesCadOptions();
    }
}
