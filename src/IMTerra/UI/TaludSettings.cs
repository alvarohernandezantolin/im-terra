using System;
using System.ComponentModel;

namespace IMTerra.UI
{
    // Calcular Talud (spec 052): opciones de ITROTTALUD. Se muestran en un diálogo con vista previa (Previews.For) y se guardan en
    // %APPDATA%\IMTerra\config.xml dentro de AppSettings.LineasRotura.Talud (sección opcional).

    /// <summary>Calcular Talud de una polilínea contra la superficie actual (ITROTTALUD).</summary>
    public class TaludSettings
    {
        [Category("1. Cota de partida"), DisplayName("Cota de la polilínea"), Description("Sí: la cota de la polilínea (la de cada vértice si son distintas: el programa de referencia dice «Variable»). No: la cota de abajo para toda la polilínea.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool OwnCota { get; set; } = true;

        [Category("1. Cota de partida"), DisplayName("Cota de partida"), Description("Cota (m) a la que se sitúa la polilínea para calcular el contacto. En la línea de comandos se dicen las cotas del terreno bajo ella (mínima, media y máxima)."), EnabledIf("UseOwnCota")]
        [DecimalPlaces(3, 0.1)]
        public double Cota { get; set; } = 0;

        [Browsable(false)] public bool UseOwnCota { get { return !OwnCota; } }

        [Category("2. Taludes"), DisplayName("Ascendente"), Description("Calcula el talud ascendente: donde el terreno queda por encima de la cota de partida (desmonte), el talud sube hacia el sentido elegido.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Ascending { get; set; } = true;

        [Category("2. Taludes"), DisplayName("Talud ascendente"), Description("Relación horizontal/vertical del talud ascendente (0,667 por defecto en el programa de referencia)."), EnabledIf("Ascending")]
        [Limits(0, 1000)]
        public double CutSlope { get; set; } = 0.667;

        [Category("2. Taludes"), DisplayName("Descendente"), Description("Calcula el talud descendente: donde el terreno queda por debajo de la cota de partida (terraplén), el talud baja hacia el sentido elegido.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Descending { get; set; } = true;

        [Category("2. Taludes"), DisplayName("Talud descendente"), Description("Relación horizontal/vertical del talud descendente (1,5 por defecto en el programa de referencia)."), EnabledIf("Descending")]
        [Limits(0, 1000)]
        public double FillSlope { get; set; } = 1.5;

        [Category("2. Taludes"), DisplayName("Taludes por tramo"), Description("Un talud distinto en algunos tramos, con el tramo numerado desde 1 en el orden de la polilínea (en la vista previa): «2=1/1.5» = tramo 2 con ascendente 1 y descendente 1,5. Varios, separados por «;». Vacío: el general en todos.")]
        public string PerSegment { get; set; } = "";

        [Category("3. Esquinas"), DisplayName("Redondear esquinas"), Description("En los vértices elegidos el talud es un cono centrado en el vértice (no la esquina con inglete): se añaden vértices al contacto. Solo se redondean las esquinas convexas hacia el lado elegido.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Round { get; set; } = false;

        [Category("3. Esquinas"), DisplayName("Vértices a redondear"), Description("Números de vértice desde 1 en el orden de la polilínea («1,3,4»). Vacío: todos."), EnabledIf("Round")]
        public string RoundVertices { get; set; } = "";

        [Category("4. Dibujo"), DisplayName("Líneas de rotura"), Description("Dibuja líneas de rotura (polilíneas 3D de dos vértices, capa SUP-TALUDES) entre la polilínea y cada vértice del contacto.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawLines { get; set; } = false;

        [Category("4. Dibujo"), DisplayName("Peines"), Description("Dibuja los peines: trazos largos y cortos entre la polilínea y el contacto (capa SUP-TALUD-PEINES).")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool DrawCombs { get; set; } = false;

        [Category("5. Peines"), DisplayName("Capa de peines"), Description("Capa donde se dibujan los peines (se crea si falta). el programa de referencia usa la misma para desmonte y terraplén."), EnabledIf("DrawCombs")]
        public string CombLayer { get; set; } = "SUP-TALUD-PEINES";

        [Category("5. Peines"), DisplayName("Color del desmonte"), Description("Color (1 a 255) de los peines del talud ascendente (rojo, 1, en el programa de referencia)."), EnabledIf("DrawCombs")]
        [Limits(1, 255)]
        public int CutColor { get; set; } = 1;

        [Category("5. Peines"), DisplayName("Color del terraplén"), Description("Color (1 a 255) de los peines del talud descendente (cian, 4, en el programa de referencia)."), EnabledIf("DrawCombs")]
        [Limits(1, 255)]
        public int FillColor { get; set; } = 4;

        [Category("5. Peines"), DisplayName("Líneas cortas entre largas"), Description("Trazos cortos que van entre dos largos (3 en el programa de referencia)."), EnabledIf("DrawCombs")]
        [Limits(0, 20)]
        public int ShortCount { get; set; } = 3;

        [Category("5. Peines"), DisplayName("Separación entre líneas"), Description("Distancia (m) entre trazos a lo largo de la polilínea (1 en el programa de referencia)."), EnabledIf("DrawCombs")]
        [Limits(0.01, 1000), DecimalPlaces(3, 0.1)]
        public double Spacing { get; set; } = 1;

        [Category("5. Peines"), DisplayName("Longitud corta"), Description("Solo cuenta su relación con la larga: el largo llega al contacto y el corto mide esta fracción de él (1/3 con 1 y 3, como el programa de referencia)."), EnabledIf("DrawCombs")]
        [Limits(0.001, 1000), DecimalPlaces(3, 0.1)]
        public double ShortLength { get; set; } = 1;

        [Category("5. Peines"), DisplayName("Longitud larga"), Description("Ver la longitud corta."), EnabledIf("DrawCombs")]
        [Limits(0.001, 1000), DecimalPlaces(3, 0.1)]
        public double LongLength { get; set; } = 3;

        [Category("5. Peines"), DisplayName("Dibujar en 3D"), Description("Los trazos llevan la cota de la polilínea y del terreno en sus extremos; si no, quedan a cota 0."), EnabledIf("DrawCombs")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool Draw3D { get; set; } = false;
    }
}
