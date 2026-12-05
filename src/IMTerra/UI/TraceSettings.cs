using System.ComponentModel;
using IMTerra.Core;

namespace IMTerra.UI
{
    // Dibujo de elementos de Alineaciones (spec 056): configuración del módulo (cuadro con vista previa, como «cfgalin» de el programa de referencia) y lo último
    // usado en cada orden. Se guardan en %APPDATA%\IMTerra\config.xml dentro de AppSettings.Axis.AlignDraw (sección opcional).

    /// <summary>Configuración de los elementos de alineación (RF-16): capa, colores, intervalo de la clotoide, tolerancias y *Modificar elementos*.</summary>
    public class TraceConfig
    {
        [Category("1. Dibujo"), DisplayName("Capa"), Description("Capa de las rectas, curvas y clotoides (el programa de referencia: EJE-ALINEACIONES, que se crea con color 7).")]
        public string Layer { get; set; } = "EJE-ALINEACIONES";

        [Category("1. Dibujo"), DisplayName("Color por capa"), Description("Sí: los elementos toman el color de la capa. No: cada tipo lleva su color en la entidad, como el programa de referencia.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ByLayer { get; set; } = false;

        [Category("1. Dibujo"), DisplayName("Color de las rectas"), Description("Índice de color (ACI). el programa de referencia: 3 (verde).")]
        [Limits(1, 255), DecimalPlaces(0, 1), EnabledIf(nameof(ByLayer), false)]
        public int LineColor { get; set; } = 3;

        [Category("1. Dibujo"), DisplayName("Color de las curvas"), Description("Índice de color (ACI). el programa de referencia: 2 (amarillo).")]
        [Limits(1, 255), DecimalPlaces(0, 1), EnabledIf(nameof(ByLayer), false)]
        public int ArcColor { get; set; } = 2;

        [Category("1. Dibujo"), DisplayName("Color de las clotoides"), Description("Índice de color (ACI). el programa de referencia: 1 (rojo).")]
        [Limits(1, 255), DecimalPlaces(0, 1), EnabledIf(nameof(ByLayer), false)]
        public int ClothoidColor { get; set; } = 1;

        [Category("1. Dibujo"), DisplayName("Intervalo de la clotoide (m)"), Description("La clotoide se dibuja como polilínea con un vértice cada este intervalo más el final (el programa de referencia: 1 m).")]
        [Limits(0.01, 100), DecimalPlaces(2, 0.5)]
        public double Interval { get; set; } = 1;

        [Category("2. Encaje"), DisplayName("Modificar elementos de referencia"), Description("Sí: los procedimientos «entre» recortan o prolongan las rectas y curvas designadas y las encadenan con los elementos nuevos (como el programa de referencia). No: solo se dibujan los nuevos.")]
        [TypeConverter(typeof(SiNoConverter))]
        public bool ModifyReferences { get; set; } = true;

        [Category("2. Encaje"), DisplayName("Tolerancia de distancias (m)"), Description("Por debajo de esta distancia dos puntos coinciden y un elemento recortado se considera nulo (el programa de referencia: 0,001).")]
        [Limits(0.000001, 1), DecimalPlaces(4, 0.001)]
        public double DistanceTolerance { get; set; } = 0.001;

        [Category("2. Encaje"), DisplayName("Tolerancia angular (gon)"), Description("Por debajo de este ángulo dos direcciones coinciden (el programa de referencia: 0,0001).")]
        [Limits(0.0000001, 1), DecimalPlaces(5, 0.0001)]
        public double AngleTolerance { get; set; } = 0.0001;
    }

    /// <summary>Lo último usado en cada orden de dibujo de alineaciones (P-6) y en los cuadros de los elementos aislados.</summary>
    public class TraceDrawSettings
    {
        public TraceConfig Config { get; set; } = new TraceConfig();

        // cuadros de los aislados
        public double LineAzimuth { get; set; } = 100;
        public double LineLength { get; set; } = 100;
        public double ArcAzimuth { get; set; } = 100;
        public double ArcRadius { get; set; } = 100;
        public double ArcLength { get; set; } = 50;
        public double ClothoidAzimuth { get; set; } = 100;
        public double ClothoidRe { get; set; } = 0;
        public double ClothoidRs { get; set; } = 100;
        public double ClothoidA { get; set; } = 50;

        // órdenes por línea de comandos
        public TraceCurveBy CurveBy { get; set; } = TraceCurveBy.Radius;
        public double CurveValue { get; set; } = 50;
        public double CurveRadius { get; set; } = 50;
        public double CccRadius { get; set; } = 50;
        public double CccA1 { get; set; } = 40;
        public double CccA2 { get; set; } = 40;
        public bool CccByLength { get; set; } = false;
        public double CcRadius { get; set; } = 50;
        public double CrcA1 { get; set; } = 25;
        public double CrcA2 { get; set; } = 25;
        public bool CrcByLength { get; set; } = false;

        /// <summary>Procedimiento elegido la última vez en la paleta (0-13).</summary>
        public int PaletteIndex { get; set; } = 0;
    }
}
