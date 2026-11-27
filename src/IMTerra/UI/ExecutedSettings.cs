using System;
using System.ComponentModel;
using System.Drawing.Design;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Obra ejecutada (spec 040): opciones de ITOBRAEJECUTADA. Se muestran en un diálogo con vista previa (Previews.For) y se guardan en %APPDATA%\IMTerra\config.xml
    // dentro de AppSettings.ObraEjecutada (sección opcional).

    [TypeConverter(typeof(EnumDisplayConverter))]
    public enum TipoListadoObra
    {
        [Description("Una fila por P.K. con las superficies total, ejecutada y por ejecutar")] Superficies,
        [Description("Volumen de cada tramo por áreas medias (como el Listado de Volúmenes de el programa de referencia; la columna Total sale a 0)")] Volumenes
    }

    /// <summary>Listado de Obra Ejecutada de un segmento frente al terreno de un estado actual (ITOBRAEJECUTADA).</summary>
    public class ExecutedCadOptions : AreasBaseOptions
    {
        [Category("1. Segmento"), DisplayName("Terreno del estado actual (.TRA)"), Description("Transversales del terreno tal como está ahora (un levantamiento de obra); se interpola entre sus P.K. como las del terreno original del segmento y debe cubrir el intervalo.")]
        [Editor(typeof(TraOpenEditor), typeof(UITypeEditor))]
        public string ActualFile { get; set; } = "";

        [Category("3. Cálculo"), DisplayName("Capa de proyecto"), Description("Capa con la que se compara el terreno: la rasante (por defecto) o la subrasante. Las capas intermedias del firme quedan fuera.")]
        public CapaMedicion Layer { get; set; } = CapaMedicion.Rasante;

        [Category("3. Cálculo"), DisplayName("Factor de desmonte"), Description("Multiplica las áreas de desmonte (esponjamiento). El listado de Ejemplo10 de el programa de referencia cuadra con 1,1.")]
        [Limits(0, 1000)]
        public double CutFactor { get; set; } = 1;

        [Category("3. Cálculo"), DisplayName("Factor de terraplén"), Description("Multiplica las áreas de terraplén (compactación). El listado de Ejemplo10 de el programa de referencia cuadra con 0,9.")]
        [Limits(0, 1000)]
        public double FillFactor { get; set; } = 1;

        [Category("3. Cálculo"), DisplayName("Superficie mínima (m²)"), Description("Cada tramo elemental de menos de esta superficie vale 0, como en el programa de referencia (0,2).")]
        [Limits(0, 100000)]
        public double MinArea { get; set; } = 0.2;

        [Category("4. Resultado"), DisplayName("Tipo de listado"), Description("Superficies por P.K. o volúmenes por tramo.")]
        public TipoListadoObra Kind { get; set; } = TipoListadoObra.Superficies;

        [Category("4. Resultado"), DisplayName("Decimales"), Description("Decimales de los listados de texto y CSV.")]
        [Limits(0, 6)]
        public int Decimals { get; set; } = 3;
    }

    /// <summary>Opciones del comando de obra ejecutada (sección opcional «ObraEjecutada» de config.xml).</summary>
    public class ExecutedSettings
    {
        public ExecutedCadOptions Executed { get; set; } = new ExecutedCadOptions();
    }
}
