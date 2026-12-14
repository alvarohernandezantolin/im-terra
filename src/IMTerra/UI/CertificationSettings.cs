using System;
using System.ComponentModel;
using System.Drawing.Design;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Certificación rápida (spec 041): opciones de ITCERTRAPIDA. Se muestran en un diálogo con vista previa (Previews.For) y se guardan en %APPDATA%\IMTerra\config.xml
    // dentro de AppSettings.CertRapida (sección opcional).

    /// <summary>Certificación rápida de un segmento con puntos medidos sobre el eje (ITCERTRAPIDA).</summary>
    public class CertificationCadOptions : AreasBaseOptions
    {
        [Category("1. Segmento"), DisplayName("Fichero de puntos"), Description("Puntos medidos sobre la plataforma, en el eje (num x y z): se proyectan sobre el eje y la cota de cada P.K. se interpola entre ellos. No hace falta que coincidan con P.K.")]
        [Editor(typeof(PointFileOpenEditor), typeof(UITypeEditor))]
        public string PointsFile { get; set; } = "";

        [Category("1. Segmento"), DisplayName("Distancia máxima al eje (m)"), Description("Los puntos a más de esta distancia del eje se descartan con aviso (por defecto 5 m).")]
        [Limits(0, 1000)]
        public double MaxDistance { get; set; } = 5;

        [Category("3. Cálculo"), DisplayName("Capa de proyecto"), Description("Capa con la que se compara el terreno y cuya cota en el eje es la cota teórica: la rasante (por defecto) o la subrasante.")]
        public CapaMedicion Layer { get; set; } = CapaMedicion.Rasante;

        [Category("3. Cálculo"), DisplayName("Factor de desmonte"), Description("Multiplica las áreas de desmonte (esponjamiento). El listado de Ejemplo10 de el programa de referencia cuadra con 1,1.")]
        [Limits(0, 1000)]
        public double CutFactor { get; set; } = 1;

        [Category("3. Cálculo"), DisplayName("Factor de terraplén"), Description("Multiplica el total de terraplén (compactación). Como en el programa de referencia, la superficie ejecutada de terraplén no lleva este factor. El listado de Ejemplo10 cuadra con 0,9.")]
        [Limits(0, 1000)]
        public double FillFactor { get; set; } = 1;

        [Category("3. Cálculo"), DisplayName("Superficie mínima (m²)"), Description("Cada tramo elemental de menos de esta superficie vale 0, como en el programa de referencia (0,2).")]
        [Limits(0, 100000)]
        public double MinArea { get; set; } = 0.2;

        [Category("4. Resultado"), DisplayName("Tipo de listado"), Description("Superficies por P.K. o volúmenes por tramo (por áreas medias, sin referencia de el programa de referencia).")]
        public TipoListadoObra Kind { get; set; } = TipoListadoObra.Superficies;

        [Category("4. Resultado"), DisplayName("Decimales"), Description("Decimales de los listados de texto y CSV.")]
        [Limits(0, 6)]
        public int Decimals { get; set; } = 3;

        [Category("4. Resultado"), DisplayName("Estado estimado (.TRA)"), Description("Escribe el estado estimado de cada P.K. (la plataforma a la cota medida) como transversales, para seguir con ITOBRAEJECUTADA. No es el .TRA que guarda el programa de referencia. Vacío: no se escribe.")]
        [Editor(typeof(TraSaveEditor), typeof(UITypeEditor))]
        public string StateFile { get; set; } = "";
    }

    /// <summary>Opciones del comando de certificación rápida (sección opcional «CertRapida» de config.xml).</summary>
    public class CertificationSettings
    {
        public CertificationCadOptions Certification { get; set; } = new CertificationCadOptions();
    }
}
